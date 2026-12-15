using System.Runtime.InteropServices;

namespace GamepadKumanda.Native;

/// <summary>XInput (xinput1_4) üzerinden gamepad okuma.</summary>
internal static partial class XInput
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Gamepad
    {
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short ThumbLX;
        public short ThumbLY;
        public short ThumbRX;
        public short ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct State
    {
        public uint PacketNumber;
        public Gamepad Gamepad;
    }

    internal const int ErrorSuccess = 0;

    [LibraryImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    internal static partial int GetState(int userIndex, out State state);

    [StructLayout(LayoutKind.Sequential)]
    private struct CapabilitiesEx
    {
        public byte Type, SubType;
        public ushort Flags;
        public Gamepad Gamepad;
        public ushort LeftMotor, RightMotor;
        public ushort VendorId, ProductId, VersionNumber, Unknown1;
        public uint Unknown2;
    }

    // Belgelenmemiş XInputGetCapabilitiesEx (sıra 108): yuvadaki kumandanın USB VID/PID'i
    [DllImport("xinput1_4.dll", EntryPoint = "#108")]
    private static extern int GetCapabilitiesEx(int one, int userIndex, int flags, out CapabilitiesEx caps);

    /// <summary>
    /// Yuvadaki kumanda 045E:028E (Xbox 360) mi: ViGEm sanal kumandaları (kendimizinki ve sızan hayaletler) böyle görünür.
    /// Okunamazsa false.
    /// </summary>
    internal static bool LooksLikeXbox360(int userIndex)
    {
        try { return GetCapabilitiesEx(1, userIndex, 0, out var c) == ErrorSuccess && c.VendorId == 0x045E && c.ProductId == 0x028E; }
        catch { return false; }
    }
}

internal static partial class XInputVibration
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Vibration { public ushort Left, Right; }

    [System.Runtime.InteropServices.LibraryImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
    private static partial int SetState(int userIndex, in Vibration v);

    /// <summary>Titreşim (0..255 → 0..65535).</summary>
    internal static void Set(int slot, byte large, byte small) => SetState(slot, new Vibration { Left = (ushort)(large * 257), Right = (ushort)(small * 257) });
}
