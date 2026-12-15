using System.Runtime.InteropServices;

namespace GamepadKumanda.Native;

/// <summary>
/// UAC onayı, kilit ekranı ve Ctrl+Alt+Del ayrı, korumalı bir masaüstünde ("Winlogon") açılır: oraya hiçbir program
/// fare/tuş gönderemez. Bu sırada girdi masaüstünü açılamaz ya da adı "Default" değildir.
/// </summary>
internal static class SecureDesktop
{
    [DllImport("user32.dll", SetLastError = true)] private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetUserObjectInformationW(nint obj, int index, char[] info, int length, out int needed);

    private const uint DesktopReadObjects = 0x0001;
    private const int UoiName = 2;

    /// <summary>Şu an korumalı masaüstü (UAC, kilit ekranı) önde mi.</summary>
    public static bool Active
    {
        get
        {
            nint d = OpenInputDesktop(0, false, DesktopReadObjects);
            if (d == 0) return true; // Winlogon masaüstüne erişim yok: korumalı masaüstü önde
            try
            {
                var buf = new char[64];
                if (!GetUserObjectInformationW(d, UoiName, buf, buf.Length * 2, out _)) return false;
                var name = new string(buf).TrimEnd('\0');
                return !name.Equals("Default", StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseDesktop(d); }
        }
    }
}
