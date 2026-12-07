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
