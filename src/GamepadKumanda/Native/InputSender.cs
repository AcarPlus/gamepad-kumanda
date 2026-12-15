using System.Runtime.InteropServices;

namespace GamepadKumanda.Native;

/// <summary>SendInput ile fare ve klavye olayları üretir.</summary>
internal static partial class InputSender
{
    private const uint InputMouse = 0, InputKeyboard = 1;
    private const uint MouseMove = 0x0001, LeftDown = 0x0002, LeftUp = 0x0004, RightDown = 0x0008, RightUp = 0x0010,
        MiddleDown = 0x0020, MiddleUp = 0x0040, XDown = 0x0080, XUp = 0x0100, Wheel = 0x0800, HWheel = 0x01000;
    private const uint KeyUp = 0x0002, ExtendedKey = 0x0001;

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public int mouseData; public uint dwFlags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion u; }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint SendInput(uint count, [In] INPUT[] inputs, int size);

    /// <summary>Bizim ürettiğimiz olayları tanımak için işaret.</summary>
    internal static readonly nint Marker = 0x47504B4D; // "GPKM"

    private static long _lastBlockedLog;

    /// <summary>Öndeki program yönetici olarak çalıştığı için tuş/fare ulaşmadığında (uygulama ekranda uyarı gösterir).</summary>
    public static event Action<string>? Blocked;
    private static long _lastBlockedWarn = -100_000, _lastElevCheck = -100_000;

    private static void Send(params INPUT[] inputs)
    {
        // Yönetici olarak çalışan pencereye Windows taklit tuş/fareyi sessizce ulaştırmaz (SendInput yine de başarılı döner)
        long t = Environment.TickCount64;
        // Navi yönetici olarak çalışıyorsa (yönetici modu) engel yok
        if (!Core.Foreground.SelfElevated && t - _lastBlockedWarn > 30_000 && t - _lastElevCheck > 1000 && (_lastElevCheck = t) > 0 && Core.Foreground.IsElevated() is true)
        {
            _lastBlockedWarn = Environment.TickCount64;
            Blocked?.Invoke(Core.Foreground.Describe());
        }
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) != 0) return;
        // Öndeki program yönetici olarak çalışıyorsa Windows taklit tuş/fareyi engeller; dakikada bir günlüğe yaz
        long now = Environment.TickCount64;
        if (now - _lastBlockedLog < 60_000) return;
        _lastBlockedLog = now;
        Core.Log.Write($"Tuş/fare gönderilemedi (hata {Marshal.GetLastPInvokeError()}), öndeki: {Core.Foreground.Describe()}");
    }

    private static INPUT Mouse(uint flags, int dx = 0, int dy = 0, int data = 0) => new()
    {
        type = InputMouse,
        u = new InputUnion { mi = new MOUSEINPUT { dx = dx, dy = dy, mouseData = data, dwFlags = flags, dwExtraInfo = Marker } }
    };

    private static INPUT Key(ushort vk, bool up) => new()
    {
        type = InputKeyboard,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = (up ? KeyUp : 0) | (IsExtended(vk) ? ExtendedKey : 0), dwExtraInfo = Marker } }
    };

    private static bool IsExtended(ushort vk) => vk is >= 0x21 and <= 0x2E or 0x5B or 0x5C or 0x5D;

    public static void MoveRelative(int dx, int dy) { if (dx != 0 || dy != 0) Send(Mouse(MouseMove, dx, dy)); }

    public static void MouseButton(MouseBtn button, bool down)
    {
        uint flag = button switch
        {
            MouseBtn.Left => down ? LeftDown : LeftUp,
            MouseBtn.Right => down ? RightDown : RightUp,
            MouseBtn.Middle => down ? MiddleDown : MiddleUp,
            MouseBtn.Back or MouseBtn.Forward => down ? XDown : XUp,
            _ => 0
        };
        int data = button == MouseBtn.Back ? 1 : button == MouseBtn.Forward ? 2 : 0;
        Send(Mouse(flag, data: data));
    }

    public static void Scroll(int vertical, int horizontal)
    {
        if (vertical != 0) Send(Mouse(Wheel, data: vertical));
        if (horizontal != 0) Send(Mouse(HWheel, data: horizontal));
    }

    public static void KeyDown(ushort vk) => Send(Key(vk, false));
    public static void KeyUpEvent(ushort vk) => Send(Key(vk, true));

    /// <summary>Tuş birleşimini bas-bırak (ör. Win+Tab).</summary>
    public static void Chord(params ushort[] vks)
    {
        var list = new List<INPUT>();
        foreach (var vk in vks) list.Add(Key(vk, false));
        for (int i = vks.Length - 1; i >= 0; i--) list.Add(Key(vks[i], true));
        Send([.. list]);
    }
}

public enum MouseBtn { Left, Right, Middle, Back, Forward }

internal static class Vk
{
    public const ushort Back = 0x08, Tab = 0x09, Enter = 0x0D, Shift = 0x10, Ctrl = 0x11, Alt = 0x12, Esc = 0x1B, Space = 0x20,
        PageUp = 0x21, PageDown = 0x22, End = 0x23, Home = 0x24, Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28, Delete = 0x2E,
        LWin = 0x5B, F4 = 0x73, F11 = 0x7A, BrowserBack = 0xA6, BrowserForward = 0xA7,
        VolumeMute = 0xAD, VolumeDown = 0xAE, VolumeUp = 0xAF, MediaNext = 0xB0, MediaPrev = 0xB1, MediaPlayPause = 0xB3,
        D = 0x44;
}
