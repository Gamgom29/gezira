import AppKit
@preconcurrency import AVFoundation
import Observation
import SwiftUI

/// A mirror. The camera is on only while its tab is on screen.
@MainActor @Observable
final class CameraService: NSObject, AVCapturePhotoCaptureDelegate {
    enum State: Equatable { case off, waiting, running, denied, missing }
    private(set) var state: State = .off
    private(set) var cameras: [(id: String, name: String)] = []
    private(set) var current = ""
    private(set) var flash = false
    var isMirrored = true

    @ObservationIgnored let session = AVCaptureSession()
    @ObservationIgnored private let photo = AVCapturePhotoOutput()
    @ObservationIgnored private let queue = DispatchQueue(label: "gezira.camera")
    @ObservationIgnored private var wanted = false
    @ObservationIgnored var onPhoto: (URL) -> Void = { _ in }
    /// The self test and previews never touch the real camera.
    @ObservationIgnored var isDisabled = false

    func setRunning(_ on: Bool) {
        guard on != wanted, !isDisabled else { return }
        wanted = on
        guard on else {
            state = .off
            queue.async { [session] in session.stopRunning() }
            return
        }
        state = .waiting
        Task {
            guard await AVCaptureDevice.requestAccess(for: .video) else { if wanted { state = .denied }; return }
            // The island may have closed while the system was asking.
            if wanted { start(current) }
        }
    }

    func select(_ id: String) { start(id) }

    private func start(_ id: String) {
        let found = AVCaptureDevice.DiscoverySession(deviceTypes: [.builtInWideAngleCamera, .external, .continuityCamera], mediaType: .video, position: .unspecified).devices
        cameras = found.map { ($0.uniqueID, $0.localizedName) }
        guard let device = found.first(where: { $0.uniqueID == id }) ?? AVCaptureDevice.default(for: .video) ?? found.first,
              let input = try? AVCaptureDeviceInput(device: device) else { state = .missing; return }
        current = device.uniqueID
        queue.async { [session, photo] in
            session.beginConfiguration()
            session.inputs.forEach { session.removeInput($0) }
            if session.canSetSessionPreset(.high) { session.sessionPreset = .high }
            if session.canAddInput(input) { session.addInput(input) }
            if !session.outputs.contains(photo), session.canAddOutput(photo) { session.addOutput(photo) }
            session.commitConfiguration()
            session.startRunning()
            let running = session.isRunning
            Task { @MainActor [weak self] in
                guard let self else { return }
                if self.wanted { self.state = running ? .running : .missing } else { self.queue.async { session.stopRunning() } }
            }
        }
    }

    func takePhoto() {
        guard state == .running else { return }
        if let c = photo.connection(with: .video), c.isVideoMirroringSupported {
            c.automaticallyAdjustsVideoMirroring = false
            c.isVideoMirrored = isMirrored
        }
        photo.capturePhoto(with: AVCapturePhotoSettings(format: [AVVideoCodecKey: AVVideoCodecType.jpeg]), delegate: self)
        flash = true
        Task { try? await Task.sleep(for: .milliseconds(120)); flash = false }
    }

    nonisolated func photoOutput(_ output: AVCapturePhotoOutput, didFinishProcessingPhoto photo: AVCapturePhoto, error: Error?) {
        guard error == nil, let data = photo.fileDataRepresentation() else { return }
        let folder = FileManager.default.urls(for: .picturesDirectory, in: .userDomainMask)[0].appendingPathComponent("Gezira")
        let f = DateFormatter()
        f.locale = Locale(identifier: "en_US_POSIX")
        f.dateFormat = "yyyy-MM-dd HH.mm.ss"
        let url = folder.appendingPathComponent("\(f.string(from: Date())).jpg")
        do {
            try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
            try data.write(to: url)
            Task { @MainActor in self.onPhoto(url) }
        } catch { NSLog("Gezira: saving the photo failed: \(error)") }
    }

    func setPreview(_ s: State) { state = s; isDisabled = true }
}

private struct CameraPreview: NSViewRepresentable {
    let session: AVCaptureSession
    let mirrored: Bool

    final class Preview: NSView {
        let video: AVCaptureVideoPreviewLayer
        init(_ s: AVCaptureSession) {
            video = AVCaptureVideoPreviewLayer(session: s)
            video.videoGravity = .resizeAspectFill
            super.init(frame: .zero)
            wantsLayer = true
            layer?.addSublayer(video)
        }
        required init?(coder: NSCoder) { nil }
        override func layout() {
            super.layout()
            CATransaction.begin(); CATransaction.setDisableActions(true)
            video.frame = bounds
            CATransaction.commit()
        }
    }

    func makeNSView(context: Context) -> Preview { Preview(session) }
    func updateNSView(_ v: Preview, context: Context) {
        guard let c = v.video.connection, c.isVideoMirroringSupported else { return }
        c.automaticallyAdjustsVideoMirroring = false
        c.isVideoMirrored = mirrored
    }
}

struct CameraView: View {
    let model: AppModel

    var body: some View {
        let camera = model.camera
        HStack(spacing: 16) {
            Spacer(minLength: 0)
            ZStack {
                Color.card
                switch camera.state {
                case .running: CameraPreview(session: camera.session, mirrored: camera.isMirrored).id(camera.current)
                case .off, .waiting: Text("بتفتح الكاميرا…").foregroundStyle(Color.ink2)
                case .missing: Text("مش لاقي كاميرا شغالة").foregroundStyle(Color.ink2)
                case .denied:
                    VStack(spacing: 9) {
                        Text("اسمح لجزيرة تستخدم الكاميرا").foregroundStyle(Color.ink2)
                        Button("افتح الإعدادات") { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Camera")!) }.buttonStyle(IslandButtonStyle())
                    }
                }
                if camera.flash { Color.white }
            }
            .font(.system(size: 13, weight: .medium))
            .clipShape(RoundedRectangle(cornerRadius: 20, style: .continuous))
            .aspectRatio(16 / 10, contentMode: .fit)
            .accessibilityLabel("صورة الكاميرا")

            VStack(spacing: 12) {
                Spacer()
                Button { camera.takePhoto() } label: {
                    Circle().fill(Color.ink).frame(width: 44, height: 44).padding(5).overlay { Circle().strokeBorder(Color.ink, lineWidth: 2.5) }.contentShape(Circle())
                }
                .buttonStyle(.plain).help("صوّر").accessibilityLabel("صوّر")
                IconButton(symbol: "arrow.left.and.right.righttriangle.left.righttriangle.right", label: camera.isMirrored ? "اعرضها زي ما الناس شايفاك" : "اعرضها زي المراية", size: 14, frame: 34) { camera.isMirrored.toggle() }
                    .foregroundStyle(camera.isMirrored ? model.sky : .ink)
                if camera.cameras.count > 1 {
                    IconButton(symbol: "arrow.triangle.2.circlepath.camera", label: "الكاميرا التانية", size: 14, frame: 34) {
                        let i = camera.cameras.firstIndex { $0.id == camera.current } ?? 0
                        camera.select(camera.cameras[(i + 1) % camera.cameras.count].id)
                    }
                }
                Spacer()
                Text("الصور بتتحفظ في Pictures/Gezira وبتظهر في الملفات").font(.system(size: 10)).foregroundStyle(Color.ink2).multilineTextAlignment(.center)
            }
            .disabled(camera.state != .running).opacity(camera.state == .running ? 1 : 0.5)
            .frame(width: 96)
            Spacer(minLength: 0)
        }
    }
}
