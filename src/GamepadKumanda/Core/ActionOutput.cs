using System.Diagnostics;
using System.Runtime.InteropServices;
using GamepadKumanda.Native;

namespace GamepadKumanda.Core;

/// <summary>Motorun eylemlerini gerçek fare/klavye/ses olaylarına çevirir.</summary>
public sealed class ActionOutput(Action<PadAction> appHandler) : IPadOutput
{
    public void MoveMouse(int dx, int dy) => InputSender.MoveRelative(dx, dy);
    public void Scroll(int vertical, int horizontal) => InputSender.Scroll(vertical, horizontal);
    public void MouseButton(MouseBtn button, bool down) => InputSender.MouseButton(button, down);

    public void Perform(PadAction a)
    {
        switch (a)
        {
            // Ses doğrudan Windows ses aygıtından değişir (oyunda da çalışsın); olmazsa ses tuşu taklidi
            case PadAction.VolumeUp: if (SystemVolume.Step(true) == null) InputSender.Chord(Vk.VolumeUp); appHandler(a); break;
            case PadAction.VolumeDown: if (SystemVolume.Step(false) == null) InputSender.Chord(Vk.VolumeDown); appHandler(a); break;
            case PadAction.Mute: if (SystemVolume.ToggleMute() == null) InputSender.Chord(Vk.VolumeMute); appHandler(a); break;
            case PadAction.PlayPause: InputSender.Chord(Vk.MediaPlayPause); break;
            case PadAction.NextTrack: InputSender.Chord(Vk.MediaNext); break;
            case PadAction.PrevTrack: InputSender.Chord(Vk.MediaPrev); break;
            case PadAction.Enter: InputSender.Chord(Vk.Enter); break;
            case PadAction.Escape: InputSender.Chord(Vk.Esc); break;
            case PadAction.Backspace: InputSender.Chord(Vk.Back); break;
            case PadAction.Space: InputSender.Chord(Vk.Space); break;
            case PadAction.ArrowUp: InputSender.Chord(Vk.Up); break;
            case PadAction.ArrowDown: InputSender.Chord(Vk.Down); break;
            case PadAction.ArrowLeft: InputSender.Chord(Vk.Left); break;
            case PadAction.ArrowRight: InputSender.Chord(Vk.Right); break;
            case PadAction.StartMenu: InputSender.Chord(Vk.LWin); break;
            // Kabuğa doğrudan sorulur: öndeki program yönetici olarak çalışsa da (oyun) Windows taklit tuşu engellese de çalışır
            case PadAction.TaskView: if (!ShellActions.Run("WindowSwitcher")) InputSender.Chord(Vk.LWin, Vk.Tab); break;
            case PadAction.ShowDesktop: if (!ShellActions.Run("ToggleDesktop")) InputSender.Chord(Vk.LWin, Vk.D); break;
            case PadAction.BrowserBack: InputSender.Chord(Vk.BrowserBack); break;
            case PadAction.BrowserForward: InputSender.Chord(Vk.BrowserForward); break;
            case PadAction.Fullscreen: InputSender.Chord(Vk.F11); break;
            case PadAction.TouchKeyboard: TouchKeyboard.Toggle(); break;
            case PadAction.LeftClick: InputSender.MouseButton(MouseBtn.Left, true); InputSender.MouseButton(MouseBtn.Left, false); break;
            case PadAction.RightClick: InputSender.MouseButton(MouseBtn.Right, true); InputSender.MouseButton(MouseBtn.Right, false); break;
            case PadAction.MiddleClick: InputSender.MouseButton(MouseBtn.Middle, true); InputSender.MouseButton(MouseBtn.Middle, false); break;
            case PadAction.CloseWindow: InputSender.Chord(Vk.Alt, Vk.F4); break;
            case PadAction.DisplayToggle or PadAction.HdrToggle:
                appHandler(a); break;
        }
    }
}

/// <summary>Explorer'a COM ile komut (Shell.Application): masaüstünü göster, görev görünümü. Taklit tuş gerektirmez.</summary>
public static class ShellActions
{
    public static bool Run(string method)
    {
        bool ok = false;
        var t = new Thread(() =>
        {
            object? shell = null;
            try
            {
                var type = Type.GetTypeFromProgID("Shell.Application");
                if (type == null) return;
                shell = Activator.CreateInstance(type);
                type.InvokeMember(method, System.Reflection.BindingFlags.InvokeMethod, null, shell, null);
                ok = true;
            }
            catch (Exception ex) { Log.Write($"Kabuk ({method}): {ex.Message}"); }
            finally { if (shell != null) try { Marshal.ReleaseComObject(shell); } catch { } }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
        return t.Join(2000) && ok;
    }
}

/// <summary>Windows dokunmatik klavyesini aç/kapa; olmazsa ekran klavyesi (osk).</summary>
public static class TouchKeyboard
{
    [ComImport, Guid("37c994e7-432b-4834-a2f7-dce1f13b834b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITipInvocation { void Toggle(nint hwnd); }

    [DllImport("user32.dll")] private static extern nint GetDesktopWindow();

    public static void Toggle()
    {
        var t = new Thread(() =>
        {
            try
            {
                if (TryToggle()) return;
                var tabtip = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), @"microsoft shared\ink\TabTip.exe");
                if (File.Exists(tabtip))
                {
                    Process.Start(new ProcessStartInfo(tabtip) { UseShellExecute = true });
                    Thread.Sleep(400);
                    if (TryToggle()) return;
                }
                Process.Start(new ProcessStartInfo("osk.exe") { UseShellExecute = true });
            }
            catch (Exception ex) { Log.Write("Klavye: " + ex.Message); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
    }

    private static bool TryToggle()
    {
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("4ce576fa-83dc-4F88-951c-9d0782b4e376"));
            if (type == null) return false;
            var tip = (ITipInvocation)Activator.CreateInstance(type)!;
            tip.Toggle(GetDesktopWindow());
            Marshal.ReleaseComObject(tip);
            return true;
        }
        catch { return false; }
    }
}

/// <summary>Win+P'deki "Yalnızca bilgisayar ekranı" ile "Genişlet" arasında geçiş.</summary>
public static class DisplayMode
{
    /// <summary>Geçişi yapar; yeni durumu döndürür (true = genişletildi).</summary>
    public static bool Toggle()
    {
        int active = System.Windows.Forms.Screen.AllScreens.Length;
        bool extend = active <= 1;
        var exe = Path.Combine(Environment.SystemDirectory, "DisplaySwitch.exe");
        Process.Start(new ProcessStartInfo(exe, extend ? "/extend" : "/internal") { UseShellExecute = false, CreateNoWindow = true });
        return extend;
    }
}

public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Navi";
    private const string LegacyName = "GamepadKumanda"; // 0.10.0 ve öncesi

    public static string InstalledExe => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Navi", "Navi.exe");

    // Test/geliştirme kopyası açılışa kendini yazmasın: kurulu sürüm varsa her zaman o başlatılır
    private static string Target => File.Exists(InstalledExe) ? InstalledExe : Environment.ProcessPath ?? InstalledExe;

    /// <summary>Eski adla ("GamepadKumanda") açılışa yazılmışsa kaydı Navi adına ve kurulu yola taşır.</summary>
    public static void MigrateLegacy()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (k?.GetValue(LegacyName) == null) return;
            k.DeleteValue(LegacyName, false);
            k.SetValue(Name, $"\"{Target}\" --tray");
            Log.Write("Açılış kaydı Navi adına taşındı");
        }
        catch (Exception ex) { Log.Write("Açılış kaydı taşınamadı: " + ex.Message); }
    }

    public static bool IsEnabled()
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(Name) is string s && s.Contains(Target, StringComparison.OrdinalIgnoreCase);
    }

    public static void Set(bool on)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue(Name, $"\"{Target}\" --tray");
        else k.DeleteValue(Name, false);
    }
}
