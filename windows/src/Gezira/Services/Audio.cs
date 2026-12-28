using System.Runtime.InteropServices;

namespace Gezira;

/// <summary>The default speaker and microphone through Windows Core Audio.</summary>
internal static class Audio
{
    public readonly record struct Output(string Id, string Name, bool IsHeadphones, int? Battery);

    public static double Volume
    {
        get => With(0, v => { v.GetMasterVolumeLevelScalar(out var f); return (double)f; }, 0.5);
        set => With(0, v => v.SetMasterVolumeLevelScalar((float)Math.Clamp(value, 0, 1), 0), 0);
    }
    public static bool IsMicMuted => With(1, v => { v.GetMute(out var m); return m; }, false);

    /// <summary>The new state, or null without a microphone.</summary>
    public static bool? ToggleMicMute() => With<bool?>(1, v => { v.GetMute(out var m); return v.SetMute(!m, 0) >= 0 ? !m : null; }, null);

    private static T With<T>(int flow, Func<IAudioEndpointVolume, T> use, T otherwise)
    {
        IMMDevice? device = null;
        object? volume = null;
        try
        {
            if (Devices.GetDefaultAudioEndpoint(flow, 1, out device) < 0) return otherwise;
            var id = typeof(IAudioEndpointVolume).GUID;
            return device!.Activate(ref id, 23, 0, out volume) < 0 ? otherwise : use((IAudioEndpointVolume)volume!);
        }
        catch (COMException) { return otherwise; }
        finally { Free(volume); Free(device); }
    }

    public static Output? Current()
    {
        IMMDevice? device = null;
        IPropertyStore? store = null;
        try
        {
            if (Devices.GetDefaultAudioEndpoint(0, 1, out device) < 0 || device!.GetId(out var id) < 0 || device.OpenPropertyStore(0, out store) < 0) return null;
            var form = Get(store!, new("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0) as uint?;
            // Headphones, headset or handset: the forms Windows reports for things worn on the ears.
            var name = Get(store!, new("b3f8fa53-0004-438e-9003-51a46e139bfc"), 6) as string ?? Get(store!, new("a45c254e-df1c-4efd-8020-67d146a850e0"), 14) as string ?? "";
            var battery = Get(store!, new("104ea319-6ee2-4701-bd47-8ddbf425bbe5"), 2) switch { byte b => b, uint u => (int?)u, _ => null };
            return new(id, name, form is 3 or 5 or 6, battery);
        }
        catch (COMException) { return null; }
        finally { Free(store); Free(device); }
    }

    private static object? Get(IPropertyStore s, Guid g, int id)
    {
        var key = new PropertyKey { Id = g, Number = id };
        if (s.GetValue(ref key, out var v) < 0) return null;
        try { return v.Type switch { 31 => Marshal.PtrToStringUni(v.Pointer), 19 => (uint)v.Pointer, 17 => (byte)v.Pointer, _ => null }; }
        finally { PropVariantClear(ref v); }
    }

    private static void Free(object? o) { if (o is not null) Marshal.ReleaseComObject(o); }
    private static IMMDeviceEnumerator? devices;
    private static IMMDeviceEnumerator Devices => devices ??= (IMMDeviceEnumerator)new MMDeviceEnumerator();

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant v);
    [StructLayout(LayoutKind.Sequential)] private struct PropertyKey { public Guid Id; public int Number; }
    [StructLayout(LayoutKind.Sequential)] private struct PropVariant { public ushort Type, R1, R2, R3; public nint Pointer, More; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out nint list);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid id, int context, nint args, [MarshalAs(UnmanagedType.IUnknown)] out object? o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore? store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetAt(int i, out PropertyKey k);
        [PreserveSig] int GetValue(ref PropertyKey k, out PropVariant v);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(nint n);
        [PreserveSig] int UnregisterControlChangeNotify(nint n);
        [PreserveSig] int GetChannelCount(out int n);
        [PreserveSig] int SetMasterVolumeLevel(float db, nint context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, nint context);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(int c, float db, nint context);
        [PreserveSig] int SetChannelVolumeLevelScalar(int c, float level, nint context);
        [PreserveSig] int GetChannelVolumeLevel(int c, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(int c, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, nint context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
