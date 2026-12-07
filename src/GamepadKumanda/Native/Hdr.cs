using System.Runtime.InteropServices;

namespace GamepadKumanda.Native;

/// <summary>
/// Windows HDR'ını (gelişmiş renk) açar/kapatır: Ayarlar › Ekran › "HDR kullan" anahtarının aynısı.
/// DisplayConfig API'si kullanılır; yönetici yetkisi ve tuş taklidi gerekmez, oyun öndeyken de çalışır.
/// </summary>
public static class Hdr
{
    private const uint QdcOnlyActivePaths = 2;
    private const int GetAdvancedColorInfo = 9, SetAdvancedColorState = 10;
    private const int PathSize = 72, ModeSize = 64;

    [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint paths, nint pathArray, ref uint modes, nint modeArray, nint topology);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref ColorInfo info);
    [DllImport("user32.dll")] private static extern int DisplayConfigSetDeviceInfo(ref ColorState state);

    [StructLayout(LayoutKind.Sequential)]
    private struct Header { public int Type; public int Size; public uint AdapterLow; public int AdapterHigh; public uint Id; }
    [StructLayout(LayoutKind.Sequential)]
    private struct ColorInfo { public Header H; public uint Value; public uint Encoding; public uint Bits; }
    [StructLayout(LayoutKind.Sequential)]
    private struct ColorState { public Header H; public uint Value; }

    /// <summary>HDR destekleyen ekran varsa HDR açık mı (biri açıksa true); yoksa null. Hiçbir şeyi değiştirmez.</summary>
    public static bool? State()
    {
        bool any = false, on = false;
        foreach (var t in Targets())
        {
            var info = new ColorInfo { H = t with { Type = GetAdvancedColorInfo, Size = Marshal.SizeOf<ColorInfo>() } };
            if (DisplayConfigGetDeviceInfo(ref info) != 0 || (info.Value & 1) == 0) continue;
            any = true;
            if ((info.Value & 2) != 0) on = true;
        }
        return any ? on : null;
    }

    /// <summary>HDR destekleyen ekranlarda HDR'ı tersine çevirir (biri açıksa hepsi kapanır). Yeni durum; HDR'lı ekran yoksa null.</summary>
    public static bool? Toggle()
    {
        var targets = Targets();
        var capable = new List<Header>();
        bool anyOn = false;
        foreach (var t in targets)
        {
            var info = new ColorInfo { H = t with { Type = GetAdvancedColorInfo, Size = Marshal.SizeOf<ColorInfo>() } };
            if (DisplayConfigGetDeviceInfo(ref info) != 0) continue;
            if ((info.Value & 1) == 0) continue; // gelişmiş renk desteklemiyor
            capable.Add(t);
            if ((info.Value & 2) != 0) anyOn = true;
        }
        if (capable.Count == 0) return null;
        bool on = !anyOn;
        int ok = 0;
        foreach (var t in capable)
        {
            var st = new ColorState { H = t with { Type = SetAdvancedColorState, Size = Marshal.SizeOf<ColorState>() }, Value = on ? 1u : 0u };
            if (DisplayConfigSetDeviceInfo(ref st) == 0) ok++;
        }
        return ok > 0 ? on : null;
    }

    private static List<Header> Targets()
    {
        var list = new List<Header>();
        if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out uint np, out uint nm) != 0 || np == 0) return list;
        nint paths = Marshal.AllocHGlobal((int)np * PathSize), modes = Marshal.AllocHGlobal((int)Math.Max(nm, 1) * ModeSize);
        try
        {
            if (QueryDisplayConfig(QdcOnlyActivePaths, ref np, paths, ref nm, modes, 0) != 0) return list;
            for (int i = 0; i < np; i++)
            {
                nint p = paths + i * PathSize;
                // DISPLAYCONFIG_PATH_INFO: sourceInfo (20 bayt) ardından targetInfo { adapterId LUID, id, ... }
                var h = new Header
                {
                    AdapterLow = (uint)Marshal.ReadInt32(p, 20),
                    AdapterHigh = Marshal.ReadInt32(p, 24),
                    Id = (uint)Marshal.ReadInt32(p, 28),
                };
                if (!list.Contains(h)) list.Add(h);
            }
        }
        finally { Marshal.FreeHGlobal(paths); Marshal.FreeHGlobal(modes); }
        return list;
    }
}
