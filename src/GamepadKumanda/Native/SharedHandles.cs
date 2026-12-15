using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GamepadKumanda.Native;

/// <summary>
/// Tek kopya kilidi ve "pencereyi göster / kapan" olayları. Navi yönetici olarak da çalışabildiği için
/// nesneler açık izinle (etkileşimli kullanıcı) ve orta bütünlük etiketiyle açılır: yoksa normal yetkili
/// ikinci kopya yönetici kopyanın kilidini açamaz, ona "göster" diyemez.
/// </summary>
internal static class SharedHandles
{
    private const string Sddl = "D:(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;IU)S:(ML;;NW;;;ME)";
    private const int ErrorAlreadyExists = 183;

    [StructLayout(LayoutKind.Sequential)]
    private struct SECURITY_ATTRIBUTES { public int nLength; public nint lpSecurityDescriptor; public int bInheritHandle; }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string sddl, uint revision, out nint sd, out uint size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateMutexW(ref SECURITY_ATTRIBUTES sa, bool initialOwner, string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateEventW(ref SECURITY_ATTRIBUTES sa, bool manualReset, bool initialState, string name);
    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint p);

    private static T WithSecurity<T>(Func<SECURITY_ATTRIBUTES, T> create)
    {
        ConvertStringSecurityDescriptorToSecurityDescriptorW(Sddl, 1, out var sd, out _);
        try { return create(new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), lpSecurityDescriptor = sd }); }
        finally { if (sd != 0) LocalFree(sd); }
    }

    /// <summary>Tek kopya kilidi. <paramref name="first"/> false: başka bir kopya çalışıyor (ya da kilide erişilemiyor).</summary>
    public static SafeWaitHandle? Mutex(string name, out bool first)
    {
        bool created = false;
        var h = WithSecurity(sa =>
        {
            var r = CreateMutexW(ref sa, true, name);
            created = !r.IsInvalid && Marshal.GetLastPInvokeError() != ErrorAlreadyExists;
            return r;
        });
        first = created;
        if (h.IsInvalid) { h.Dispose(); return null; }
        return h;
    }

    /// <summary>Kendiliğinden sıfırlanan adlı olay (başka kopya <see cref="Signal"/> ile tetikler).</summary>
    public static WaitHandle Event(string name)
    {
        var h = WithSecurity(sa => CreateEventW(ref sa, false, false, name));
        if (h.IsInvalid) throw new IOException("Olay açılamadı: " + name + " (hata " + Marshal.GetLastPInvokeError() + ")");
        return new Handle(h);
    }

    /// <summary>Çalışan kopyanın adlı olayını tetikler. Olay yoksa false.</summary>
    public static bool Signal(string name)
    {
        try { using var e = EventWaitHandle.OpenExisting(name); return e.Set(); }
        catch { return false; }
    }

    private sealed class Handle : WaitHandle
    {
        public Handle(SafeWaitHandle h) => SafeWaitHandle = h;
    }
}
