using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GamepadKumanda.Native;

internal static partial class Win32
{
    // ---- Yüksek çözünürlüklü bekleme ----
    private const uint CreateWaitableTimerHighResolution = 0x00000002;
    private const uint TimerAllAccess = 0x1F0003;

    [LibraryImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWaitableTimerEx(nint attributes, string? name, uint flags, uint access);
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWaitableTimer(nint timer, in long dueTime, int period, nint completion, nint arg, [MarshalAs(UnmanagedType.Bool)] bool resume);
    [LibraryImport("kernel32.dll")]
    private static partial uint WaitForSingleObject(nint handle, uint ms);
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);

    internal sealed class PreciseSleeper : IDisposable
    {
        private readonly nint _timer = CreateWaitableTimerEx(0, null, CreateWaitableTimerHighResolution, TimerAllAccess);
        public void Sleep(double ms)
        {
            if (_timer == 0) { Thread.Sleep(Math.Max(1, (int)ms)); return; }
            long due = -(long)(ms * 10_000); // 100 ns birimi, göreli
            if (SetWaitableTimer(_timer, in due, 0, 0, 0, false)) WaitForSingleObject(_timer, 1000);
            else Thread.Sleep(Math.Max(1, (int)ms));
        }
        public void Dispose() { if (_timer != 0) CloseHandle(_timer); }
    }
}
