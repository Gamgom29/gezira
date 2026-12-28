using System.Net.Http.Headers;
using System.Windows.Media.Imaging;

namespace Gezira;

internal static class Web
{
    public static readonly HttpClient Client = Make();
    private static HttpClient Make()
    {
        var c = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5), AutomaticDecompression = System.Net.DecompressionMethods.All })
        { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 20_000_000 };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Gezira", "0.1"));
        return c;
    }

    /// <summary>Null when it could not be read, for whatever reason.</summary>
    public static async Task<string?> Text(string url)
    {
        try
        {
            using var r = await Client.GetAsync(url);
            return r.IsSuccessStatusCode ? await r.Content.ReadAsStringAsync() : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException) { return null; }
    }

    public static async Task<ImageSource?> Image(string url)
    {
        try { return Image(await Client.GetByteArrayAsync(url)); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return null; }
    }

    public static ImageSource? Image(byte[] data, int width = 0)
    {
        try
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            if (width > 0) b.DecodePixelWidth = width;
            b.StreamSource = new MemoryStream(data);
            b.EndInit();
            b.Freeze();
            return b;
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or IOException or ArgumentException or System.Runtime.InteropServices.COMException) { return null; }
    }

    /// <summary>Opens a web page, a file or a settings page with whatever Windows uses for it.</summary>
    public static bool Open(string target)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true })?.Dispose(); return true; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { return false; }
    }
}
