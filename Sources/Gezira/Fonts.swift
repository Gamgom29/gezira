import CoreText
import SwiftUI

/// IBM Plex Sans Arabic for everything written; the files are inside the app.
/// Without them it falls back to the system's font.
enum AppFont {
    static let isPlex: Bool = {
        var folder = Bundle.main.resourceURL?.appendingPathComponent("Fonts")
        #if DEBUG
        if folder.map({ !FileManager.default.fileExists(atPath: $0.path) }) ?? true {
            folder = URL(fileURLWithPath: #filePath).deletingLastPathComponent().appendingPathComponent("../../Resources/Fonts").standardizedFileURL
        }
        #endif
        let files = folder.flatMap { try? FileManager.default.contentsOfDirectory(at: $0, includingPropertiesForKeys: nil) } ?? []
        for f in files where f.pathExtension == "ttf" { CTFontManagerRegisterFontsForURL(f as CFURL, .process, nil) }
        return NSFont(name: "IBMPlexSansArabic", size: 12) != nil
    }()

    static func name(_ w: Font.Weight) -> String {
        switch w {
        case .bold, .heavy, .black: "IBMPlexSansArabic-Bold"
        case .semibold: "IBMPlexSansArabic-SmBld"
        case .medium: "IBMPlexSansArabic-Medm"
        default: "IBMPlexSansArabic"
        }
    }
}

extension Font {
    /// The app's font. Rounded, serif and monospaced designs stay the system's.
    static func ui(size: CGFloat, weight: Font.Weight = .regular, design: Font.Design = .default) -> Font {
        AppFont.isPlex && design == .default ? .custom(AppFont.name(weight), fixedSize: size) : .system(size: size, weight: weight, design: design)
    }
}

extension Font {
    /// Verses keep the system's font: Plex stacks some marks of the mushaf on top of each other.
    static func quran(size: CGFloat) -> Font { .system(size: size, weight: .medium) }
}

extension NSFont {
    static func ui(ofSize size: CGFloat) -> NSFont {
        AppFont.isPlex ? NSFont(name: AppFont.name(.semibold), size: size)! : .systemFont(ofSize: size, weight: .semibold)
    }
}
