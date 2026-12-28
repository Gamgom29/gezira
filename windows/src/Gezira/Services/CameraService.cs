using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;

namespace Gezira;

public enum CameraState { Off, Waiting, Running, Denied, Missing }

/// <summary>A mirror. The camera is on only while its page is on screen.</summary>
public sealed class CameraService
{
    public CameraState State { get; private set; }
    public IReadOnlyList<(string Id, string Name)> Cameras { get; private set; } = [];
    public string Current { get; private set; } = "";
    public bool Flash { get; private set; }
    public bool IsMirrored { get; set; } = true;
    public WriteableBitmap? Picture { get; private set; }
    public Action<string> OnPhoto = _ => { };
    public Action Changed = () => { };
    /// <summary>Previews never touch the real camera.</summary>
    public bool IsDisabled;

    private readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    private MediaCapture? capture;
    private MediaFrameReader? reader;
    private bool wanted, drawing;
    private int turn;

    public void SetRunning(bool on)
    {
        if (on == wanted || IsDisabled) return;
        wanted = on;
        if (on) Start(Current); else { turn++; State = CameraState.Off; Picture = null; Drop(); }
    }

    public void Next()
    {
        if (Cameras.Count < 2) return;
        var i = Cameras.ToList().FindIndex(c => c.Id == Current);
        Start(Cameras[(i + 1) % Cameras.Count].Id);
    }

    private async void Start(string id)
    {
        var mine = ++turn;
        Drop();
        State = CameraState.Waiting;
        Changed();
        var c = new MediaCapture();
        try
        {
            var all = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
            Cameras = [.. all.Select(d => (d.Id, d.Name))];
            var device = all.FirstOrDefault(d => d.Id == id) ?? all.FirstOrDefault(d => d.IsDefault) ?? all.FirstOrDefault();
            if (device is null) { c.Dispose(); if (mine == turn) { State = CameraState.Missing; Changed(); } return; }
            Current = device.Id;
            await c.InitializeAsync(new() { VideoDeviceId = device.Id, StreamingCaptureMode = StreamingCaptureMode.Video, MemoryPreference = MediaCaptureMemoryPreference.Cpu, SharingMode = MediaCaptureSharingMode.ExclusiveControl });
            var source = c.FrameSources.Values.Where(s => s.Info.SourceKind == MediaFrameSourceKind.Color)
                .OrderBy(s => s.Info.MediaStreamType == MediaStreamType.VideoPreview ? 0 : 1).First();
            // Enough for its place in the island, and light on the processor.
            var format = source.SupportedFormats.Where(f => f.VideoFormat.Width is >= 640 and <= 1280 && f.FrameRate.Numerator >= 24 * f.FrameRate.Denominator).OrderByDescending(f => f.VideoFormat.Width).FirstOrDefault();
            if (format is not null) await source.SetFormatAsync(format);
            var r = await c.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Bgra8);
            r.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
            r.FrameArrived += (_, _) => { if (!drawing) { drawing = true; ui.BeginInvoke(DispatcherPriority.Render, () => { try { Draw(r); } finally { drawing = false; } }); } };
            // The island may have closed while the camera was opening.
            if (mine != turn) { r.Dispose(); c.Dispose(); return; }
            capture = c; reader = r;
            await r.StartAsync();
            if (mine != turn) return;
            State = CameraState.Running;
        }
        catch (UnauthorizedAccessException) { c.Dispose(); if (mine == turn) State = CameraState.Denied; }
        catch (Exception e) { Log.Write($"camera: {e.Message}"); c.Dispose(); if (mine == turn) State = CameraState.Missing; }
        Changed();
    }

    private unsafe void Draw(MediaFrameReader from)
    {
        if (reader != from) return;
        using var frame = from.TryAcquireLatestFrame();
        using var b = frame?.VideoMediaFrame?.SoftwareBitmap;
        if (b is null) return;
        using var p = b.BitmapAlphaMode == BitmapAlphaMode.Premultiplied && b.BitmapPixelFormat == BitmapPixelFormat.Bgra8 ? null : SoftwareBitmap.Convert(b, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var s = p ?? b;
        var isNew = Picture is null || Picture.PixelWidth != s.PixelWidth || Picture.PixelHeight != s.PixelHeight;
        if (isNew) Picture = new(s.PixelWidth, s.PixelHeight, 96, 96, PixelFormats.Bgr32, null);
        var buffer = new Windows.Storage.Streams.Buffer((uint)(s.PixelWidth * s.PixelHeight * 4));
        s.CopyToBuffer(buffer);
        Picture!.WritePixels(new(0, 0, s.PixelWidth, s.PixelHeight), System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.ToArray(buffer), s.PixelWidth * 4, 0);
        if (isNew) Changed();
    }

    private void Drop()
    {
        var (c, r) = (capture, reader);
        capture = null; reader = null;
        if (c is null) return;
        _ = Task.Run(async () => { try { if (r is not null) { await r.StopAsync(); r.Dispose(); } } finally { c.Dispose(); } });
    }

    /// <summary>Saves what the mirror shows in Pictures\Gezira.</summary>
    public async void TakePhoto()
    {
        if (State != CameraState.Running || Picture is null) return;
        BitmapSource shot = new WriteableBitmap(Picture);
        if (IsMirrored) shot = new TransformedBitmap(shot, new ScaleTransform(-1, 1));
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Gezira");
        var path = Path.Combine(folder, $"{DateTime.Now:yyyy-MM-dd HH.mm.ss}.jpg");
        try
        {
            Directory.CreateDirectory(folder);
            var e = new JpegBitmapEncoder { QualityLevel = 93 };
            e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(shot));
            await using (var f = File.Create(path)) e.Save(f);
            OnPhoto(path);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Log.Write($"saving the photo failed: {x.Message}"); return; }
        Flash = true; Changed();
        await Task.Delay(120);
        Flash = false; Changed();
    }

    public void SetPreview(CameraState s) { State = s; IsDisabled = true; }
}
