using System.Runtime.InteropServices;

namespace MonnyNotch;

/// <summary>Default speaker (or microphone) volume, mute, peak level and name through Windows Core Audio (no extra packages).</summary>
internal sealed class AudioEndpoint
{
    IAudioEndpointVolume? vol;
    IAudioMeterInformation? meter;
    DateTime acquired = DateTime.MinValue;
    Guid ctx = Guid.Empty;
    Listener? listener;

    /// <summary>Raised (off the main thread) when the volume or mute of the current device changes.</summary>
    public event Action? Changed;
    readonly int flow; // eRender = 0, eCapture = 1
    string? name;

    public AudioEndpoint(bool capture = false) => flow = capture ? 1 : 0;

    /// <summary>Friendly name of the current default device, as Windows shows it.</summary>
    public string? DeviceName()
    {
        if (!wantName) { wantName = true; acquired = DateTime.MinValue; }
        Ensure();
        return name;
    }
    bool wantName;

    void Ensure()
    {
        if (vol != null && (DateTime.Now - acquired).TotalSeconds < 12) return;
        try
        {
            if (vol != null) { if (listener != null) vol.UnregisterControlChangeNotify(listener); Marshal.ReleaseComObject(vol); }
            if (meter != null) Marshal.ReleaseComObject(meter);
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            en.GetDefaultAudioEndpoint(flow, 1, out var dev); // eMultimedia
            name = wantName ? ReadName(dev) : null;
            var iid = typeof(IAudioEndpointVolume).GUID;
            dev.Activate(ref iid, 23, IntPtr.Zero, out var v);
            vol = (IAudioEndpointVolume)v;
            iid = typeof(IAudioMeterInformation).GUID;
            dev.Activate(ref iid, 23, IntPtr.Zero, out var m);
            meter = (IAudioMeterInformation)m;
            if (Changed != null) { listener ??= new Listener(this); vol.RegisterControlChangeNotify(listener); }
            Marshal.ReleaseComObject(dev);
            Marshal.ReleaseComObject(en);
        }
        catch { vol = null; meter = null; name = null; }
        acquired = DateTime.Now;
    }

    public (float level, bool muted, bool ok) GetVolume()
    {
        Ensure();
        try
        {
            if (vol == null) return (0, false, false);
            vol.GetMasterVolumeLevelScalar(out var l);
            vol.GetMute(out var m);
            return (l, m, true);
        }
        catch { vol = null; return (0, false, false); }
    }

    public void SetVolume(float level)
    {
        Ensure();
        try { vol?.SetMasterVolumeLevelScalar(Math.Clamp(level, 0f, 1f), ref ctx); } catch { vol = null; }
    }

    public void ToggleMute()
    {
        Ensure();
        try { if (vol == null) return; vol.GetMute(out var m); vol.SetMute(!m, ref ctx); } catch { vol = null; }
    }

    public float Peak()
    {
        Ensure();
        try { if (meter == null) return 0; meter.GetPeakValue(out var p); return p; }
        catch { meter = null; return 0; }
    }

    static string? ReadName(IMMDevice dev)
    {
        try
        {
            dev.OpenPropertyStore(0, out var store); // read only
            var key = new PropertyKey { Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 }; // Device_FriendlyName
            store.GetValue(ref key, out var value);
            var result = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null; // VT_LPWSTR
            PropVariantClear(ref value);
            Marshal.ReleaseComObject(store);
            return result;
        }
        catch { return null; }
    }

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Format; public int Id; }
    [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Pointer, Extra; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int count);
        void GetAt(int index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        void OpenPropertyStore(int access, out IPropertyStore store);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IAudioEndpointVolumeCallback cb);
        void UnregisterControlChangeNotify(IAudioEndpointVolumeCallback cb);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float level, ref Guid ctx);
        void SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint ch, float level, ref Guid ctx);
        void SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
        void GetChannelVolumeLevel(uint ch, out float level);
        void GetChannelVolumeLevelScalar(uint ch, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr data);
    }

    sealed class Listener : IAudioEndpointVolumeCallback
    {
        readonly AudioEndpoint owner;
        public Listener(AudioEndpoint o) => owner = o;
        public int OnNotify(IntPtr data) { owner.Changed?.Invoke(); return 0; }
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        void GetPeakValue(out float peak);
    }
}
