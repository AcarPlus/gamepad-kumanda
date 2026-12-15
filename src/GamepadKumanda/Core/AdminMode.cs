using System.Diagnostics;

namespace GamepadKumanda.Core;

/// <summary>
/// Yönetici modu: Windows, yönetici olarak çalışan pencerelere (bazı oyunlar, Görev Yöneticisi) normal yetkili
/// programın taklit fare/tuşunu iletmez. Bu modda kurulu Navi, Program Files'taki kopyasını "Navi Yonetici"
/// görevi üzerinden UAC sormadan yönetici olarak başlatıp kendisi kapanır.
/// Görev yalnız yöneticinin yazabildiği Program Files'taki kopyayı çalıştırır; kullanıcının yazabildiği
/// %LOCALAPPDATA% kopyası hiçbir zaman sorusuz yönetici olmaz.
/// </summary>
public static class AdminMode
{
    public const string TaskName = "Navi Yonetici";
    public const string Script = "navi-yonetici-gorev.ps1";

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Navi");
    public static string Exe => Path.Combine(Dir, "Navi.exe");

    /// <summary>Bu kopya yönetici olarak mı çalışıyor.</summary>
    public static bool SelfElevated => Foreground.SelfElevated;

    public static bool TaskInstalled => GameHider.RunSchtasks(["/query", "/tn", TaskName]);

    /// <summary>Kurulu (%LOCALAPPDATA%) sürüm mü çalışıyor (test kopyası değil).</summary>
    public static bool RunningInstalled => SamePath(Environment.ProcessPath, Autostart.InstalledExe);

    /// <summary>Program Files'taki kopya kurulu sürümle aynı mı (boyut + değiştirilme zamanı; kopyalama zamanı korur).</summary>
    public static bool CopyCurrent => SameFile(Autostart.InstalledExe, Exe);

    internal static bool SamePath(string? a, string? b) =>
        a != null && b != null && string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    internal static bool SameFile(string a, string b)
    {
        try
        {
            var x = new FileInfo(a); var y = new FileInfo(b);
            return x.Exists && y.Exists && x.Length == y.Length && Math.Abs((x.LastWriteTimeUtc - y.LastWriteTimeUtc).TotalSeconds) < 2;
        }
        catch { return false; }
    }

    /// <summary>Açılışta yönetici kopyasına devretmeli mi: kurulu sürüm, normal yetkili, görev kurulu ve kopya güncel.</summary>
    public static bool ShouldHandOff() => !SelfElevated && RunningInstalled && File.Exists(Exe) && CopyCurrent && TaskInstalled;

    /// <summary>Yönetici kopyasını görevle başlatır (UAC sormaz).</summary>
    public static bool StartElevated() => GameHider.RunSchtasks(["/run", "/tn", TaskName]);

    /// <summary>Yeni kopya açılınca pencereyi göstermesini söyler (en çok <paramref name="ms"/> bekler).</summary>
    public static bool ShowWhenReady(string showEvent, int ms = 15000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            if (Native.SharedHandles.Signal(showEvent)) return true;
            Thread.Sleep(200);
        }
        return false;
    }

    /// <summary>Görevi kurar ve kurulu sürümü Program Files'a kopyalar (bir kez UAC onayı). Kuruldu mu döner.</summary>
    public static bool Install()
    {
        var source = Path.GetDirectoryName(Autostart.InstalledExe)!;
        if (!RunScript($"-Kaynak \"{source}\"", wait: true)) return false;
        return TaskInstalled && CopyCurrent;
    }

    /// <summary>Görevi ve Program Files kopyasını kaldırır. Görev silindi mi döner (kopya, Navi kapanınca silinir).</summary>
    public static bool Remove()
    {
        if (!RunScript("-Kaldir", wait: false)) return false;
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 30000)
        {
            if (!TaskInstalled) return true;
            Thread.Sleep(300);
        }
        return false;
    }

    private static bool RunScript(string args, bool wait)
    {
        var ps1 = Path.Combine(AppContext.BaseDirectory, Script);
        if (!File.Exists(ps1)) { Log.Write("Yönetici modu: " + Script + " bulunamadı"); return false; }
        try
        {
            var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{ps1}\" {args}")
            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
            using var p = Process.Start(psi);
            if (p == null) return false;
            if (wait && !p.WaitForExit(120_000)) return false;
            return !wait || p.ExitCode == 0;
        }
        catch (Exception ex) { Log.Write("Yönetici modu: " + ex.Message); return false; } // UAC iptal
    }
}
