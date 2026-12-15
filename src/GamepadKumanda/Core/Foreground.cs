using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GamepadKumanda.Core;

/// <summary>Öndeki pencerenin hangi programa ait olduğunu söyler (günlükte tanı için).</summary>
public static class Foreground
{
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(nint process, uint access, out nint token);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(nint token, int cls, out int info, int len, out int retLen);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint h);

    /// <summary>"oyun.exe" ya da "oyun.exe (yönetici)" gibi kısa bir açıklama.</summary>
    public static string Describe()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == 0) return "yok";
            GetWindowThreadProcessId(hwnd, out uint pid);
            string name;
            try { name = Process.GetProcessById((int)pid).ProcessName; } catch { name = "pid " + pid; }
            if (pid == Environment.ProcessId) return name + " (bu uygulama)";
            return Elevated(pid) switch
            {
                true => name + " (yönetici)",
                null => name + " (yetki okunamadı)",
                _ => name,
            };
        }
        catch { return "?"; }
    }

    /// <summary>Öndeki pencere yönetici olarak mı çalışıyor (bu uygulama değilse).</summary>
    public static bool? IsElevated()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == 0) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == Environment.ProcessId ? false : Elevated(pid);
    }

    private static bool? _self;

    /// <summary>Bu uygulama yönetici olarak mı çalışıyor (öyleyse yönetici pencerelere de fare/tuş gönderebilir).</summary>
    public static bool SelfElevated => _self ??= Elevated((uint)Environment.ProcessId) == true;

    private static bool? Elevated(uint pid)
    {
        nint p = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (p == 0) return null;
        try
        {
            if (!OpenProcessToken(p, 0x0008 /* TOKEN_QUERY */, out var tok)) return null;
            try { return GetTokenInformation(tok, 20 /* TokenElevation */, out int elevated, 4, out _) ? elevated != 0 : null; }
            finally { CloseHandle(tok); }
        }
        finally { CloseHandle(p); }
    }
}
