using System.Runtime.InteropServices;

namespace GamepadKumanda.Core;

/// <summary>
/// Windows ses düzeyini doğrudan Core Audio ile değiştirir. Ses tuşu taklidi (SendInput) bazı oyunlarda
/// (yönetici olarak çalışan ya da klavyeyi kendine alan) hiç ulaşmıyor; bu yol öndeki pencereden bağımsız çalışır.
/// </summary>
public static class SystemVolume
{
    private static Guid _ctx = Guid.Empty;

    /// <summary>Sesi bir adım (Windows'ta genelde %2) açar/kısar; yeni düzeyi (0–1) döndürür, olmazsa null.</summary>
    public static float? Step(bool up)
    {
        var v = Open();
        if (v == null) return null;
        try
        {
            v.GetMute(out bool muted);
            if (muted && up) v.SetMute(false, ref _ctx);
            Marshal.ThrowExceptionForHR(up ? v.VolumeStepUp(ref _ctx) : v.VolumeStepDown(ref _ctx));
            v.GetMasterVolumeLevelScalar(out float level);
            return level;
        }
        catch (Exception ex) { Log.Write("Ses: " + ex.Message); return null; }
        finally { Marshal.ReleaseComObject(v); }
    }

    /// <summary>Sessizi aç/kapa; yeni durumu döndürür (true = sessiz), olmazsa null.</summary>
    public static bool? ToggleMute()
    {
        var v = Open();
        if (v == null) return null;
        try
        {
            v.GetMute(out bool muted);
            Marshal.ThrowExceptionForHR(v.SetMute(!muted, ref _ctx));
            return !muted;
        }
        catch (Exception ex) { Log.Write("Ses: " + ex.Message); return null; }
        finally { Marshal.ReleaseComObject(v); }
    }

    /// <summary>Şu anki düzey (0–1) ve sessiz durumu; okunamazsa null.</summary>
    public static (float Level, bool Muted)? Read()
    {
        var v = Open();
        if (v == null) return null;
        try
        {
            v.GetMasterVolumeLevelScalar(out float level);
            v.GetMute(out bool muted);
            return (level, muted);
        }
        catch { return null; }
        finally { Marshal.ReleaseComObject(v); }
    }

    private static IAudioEndpointVolume? Open()
    {
        try
        {
            var en = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
            try
            {
                if (en.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var dev) != 0 || dev == null) return null;
                try
                {
                    var iid = typeof(IAudioEndpointVolume).GUID;
                    if (dev.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out var obj) != 0) return null;
                    return (IAudioEndpointVolume)obj;
                }
                finally { Marshal.ReleaseComObject(dev); }
            }
            finally { Marshal.ReleaseComObject(en); }
        }
        catch (Exception ex) { Log.Write("Ses aygıtı açılamadı: " + ex.Message); return null; }
    }
}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
    [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
    [PreserveSig] int GetChannelCount(out uint count);
    [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid ctx);
    [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
    [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
    [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid ctx);
    [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid ctx);
    [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
    [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    [PreserveSig] int GetVolumeStepInfo(out uint step, out uint stepCount);
    [PreserveSig] int VolumeStepUp(ref Guid ctx);
    [PreserveSig] int VolumeStepDown(ref Guid ctx);
}
