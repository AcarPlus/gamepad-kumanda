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
