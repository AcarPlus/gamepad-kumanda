using System.Diagnostics;

namespace GamepadKumanda.Core;

/// <summary>
/// Gerçek kumandayı HidHide ile diğer programlardan (oyunlar, Stremio) gizler; yalnız bu uygulama görür.
/// HidHide denetim aygıtı aynı anda tek istemciye açılır: CLI kısa çalışır, girdi kapatılır, takılırsa öldürülür.
/// </summary>
public static class GameHider
{
    private static readonly object Gate = new();

    public static string? CliPath
    {
        get
        {
            foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"C:\Program Files" })
            {
                var p = Path.Combine(root, "Nefarius Software Solutions", "HidHide", "x64", "HidHideCLI.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }
    }

    public static bool Installed => CliPath != null;

    public const string RestartTask = "GamepadKumanda Kumanda Yenile";
    private static readonly HashSet<string> Restarted = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Yeniden başlatma görevi kurulu mu (yönetici görevi, bir kez UAC ile kurulur).</summary>
    public static bool RestartTaskInstalled => RunSchtasks(["/query", "/tn", RestartTask]);

    /// <summary>
    /// Gizleme yalnız yeni açılan bağlantılara etkili: önceden açık programlar (Steam, Stremio) gerçek kumandayı görmeye devam eder.
    /// Bu oturumda ilk kez gizlenen aygıt varsa kumanda yönetici göreviyle bir kez yeniden başlatılır (yeniden bağlanınca döngüye girmez).
    /// </summary>
    /// <returns>false: yeniden başlatılması gerekiyordu ama görev kurulu değil (kullanıcı çıkar-tak yapmalı).</returns>
    public static bool RestartOnce(IEnumerable<string> ids)
    {
        bool fresh = false;
        lock (Gate) foreach (var id in ids) fresh |= Restarted.Add(id);
        if (!fresh) return true;
        // Yeniden başlatma, aygıtı tutan her program bırakmayı kabul ederse olur. Bu PC'de Explorer, XboxService ve
        // GameInputRedistService (ve XInput ile okuyan Navi'nin kendisi) her seferinde reddediyor (Kernel-PnP olay 225);
        // her ret aygıta DN_NEED_RESTART koyar. Bayrak varsa denemek boşuna, yalnız aygıtı tutanlara bir bırakma isteği daha gider.
        if (ids.Where(IsXInputInterface).Any(Native.DeviceTree.NeedsRestart))
        {
            Log.Write("Kumanda yeniden başlatılmadı: önceki deneme reddedilmiş, aygıt çıkar-tak bekliyor (önceden açık programlar için kumandayı çıkar-tak)");
            return true;
        }
        if (Foreground.SelfElevated)
        {
            // Görev de aynı pnputil işini yapar ve aynı nedenle reddedilir; ikinci kez denenmez
            if (!RestartNow(ids)) Log.Write("Önceden açık programlar (Stremio, Steam) kumandayı görmeye devam edebilir: gerekirse kumandayı çıkar-tak");
            return true;
        }
        // schtasks yalnız görevin başladığını söyler; pnputil'in sonucu görevin içinde kalır
        if (RunSchtasks(["/run", "/tn", RestartTask])) { Log.Write("Kumanda yenileme görevi çalıştırıldı (önceden açık programlar da artık göremesin)"); return true; }
        Log.Write("Kumanda yenileme görevi kurulu değil: önceden açık programlar kumandayı çıkar-tak yapılana kadar görebilir");
        return false;
    }

    /// <summary>
    /// Kumandanın USB arabirimini hemen yeniden başlatır: açık bağlantılar kopar, programlar aygıtı yeniden açar
    /// (gizliyse göremez). Yönetici yetkisi ister.
    /// </summary>
    public static bool RestartNow(IEnumerable<string> ids)
    {
        bool ok = false;
        foreach (var id in ids)
        {
            if (!IsXInputInterface(id)) continue;
            try
            {
                var psi = new ProcessStartInfo("pnputil.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                psi.ArgumentList.Add("/restart-device"); psi.ArgumentList.Add(id);
                using var p = Process.Start(psi)!;
                p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync();
                ok |= p.WaitForExit(15000) && p.ExitCode == 0;
            }
            catch (Exception ex) { Log.Write("Kumanda yeniden başlatılamadı: " + ex.Message); }
        }
        Log.Write(ok ? "Kumanda yeniden başlatıldı" : "Kumanda yeniden başlatılamadı: aygıtı tutan programlar bırakmadı (Olay Görüntüleyicisi › Sistem › Kernel-PnP 225)");
        return ok;
    }

    /// <summary>XInput'un açtığı USB arabirimi (USB\...&amp;MI_..): yeniden başlatılan aygıt.</summary>
    internal static bool IsXInputInterface(string id) =>
        id.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) && id.Contains("&MI_", StringComparison.OrdinalIgnoreCase);

    internal static bool RunSchtasks(string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync();
            return p.WaitForExit(5000) && p.ExitCode == 0;
        }
        catch { return false; }
    }

    internal static readonly string[] SystemUi =
    [
        Path.Combine(Environment.SystemDirectory, "consent.exe"),
        Path.Combine(Environment.SystemDirectory, "LogonUI.exe"),
    ];

    /// <summary>Gerçek kumandaları gizler, bu uygulamayı beyaz listeye ekler, gizlemeyi açar. Gizlenen aygıtları döndürür (hata: null).</summary>
    public static List<string>? Enable()
    {
        lock (Gate)
        {
            List<string> ids;
            try { ids = PhysicalDevices(Native.DeviceTree.PresentIds(), Native.DeviceTree.Parent); }
            catch (Exception ex) { Log.Write("Kumanda aygıtları okunamadı: " + ex.Message); return null; }
            var args = new List<string>();
            if (Environment.ProcessPath is { } exe) { args.Add("--app-reg"); args.Add(exe); }
            // UAC onayı ve kilit ekranı gerçek kumandayı görsün (Windows'un D-pad + A gezintisi); oyun etkilenmez
            foreach (var ui in SystemUi) if (File.Exists(ui)) { args.Add("--app-reg"); args.Add(ui); }
            args.Add("--inv-off");
            foreach (var id in ids) { args.Add("--dev-hide"); args.Add(id); }
            args.Add("--cloak-on");
            if (Run(args) == null) return null;
            Log.Write($"Kumanda oyunlardan gizlendi ({ids.Count} aygıt: {string.Join(", ", ids)})");
            return ids;
        }
    }

    public static void Disable()
    {
        lock (Gate)
        {
            if (Run(["--cloak-off"]) != null) Log.Write("Kumanda gizlemesi kapandı");
        }
    }

    public static bool? Cloaked()
    {
        lock (Gate)
        {
            var o = Run(["--cloak-state"]);
            return o == null ? null : o.Contains("--cloak-on");
        }
    }

    /// <summary>
    /// Gizlenecek gerçek kumanda aygıtları: XInput uyumlu HID aygıtı (kimliğinde "&amp;IG_") ve onun üst aygıtı (XInput'un açtığı USB arabirimi).
    /// Ata zincirinde ROOT\ olan (ViGEm sanal kumandası) atlanır. HidHide'ın "--dev-gaming" çıktısı Türkçe adlarda yarıda kesildiği için kullanılmaz.
    /// </summary>
    internal static List<string> PhysicalDevices(IEnumerable<string> presentIds, Func<string, string?> parentOf)
    {
        var ids = new List<string>();
        foreach (var id in presentIds)
        {
            if (id.IndexOf("&IG_", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var parent = parentOf(id);
            if (parent == null) continue;
            bool virtualPad = false;
            for (string? a = parent; a != null && !virtualPad; a = parentOf(a))
            {
                if (a.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase)) virtualPad = true;
                if (a.StartsWith(@"HTREE\", StringComparison.OrdinalIgnoreCase) || a.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase)) break;
            }
            if (virtualPad) continue;
            foreach (var x in new[] { parent, id })
                if (!ids.Contains(x, StringComparer.OrdinalIgnoreCase)) ids.Add(x);
        }
        return ids;
    }

    private static string? Run(IReadOnlyList<string> args)
    {
        var cli = CliPath;
        if (cli == null) return null;
        try
        {
            var psi = new ProcessStartInfo(cli) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            p.StandardInput.Close();   // argümansız kalırsa etkileşimli moda girip denetim aygıtını kilitlemesin
            var outTask = p.StandardOutput.ReadToEndAsync();
            var errTask = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(5000)) { try { p.Kill(); } catch { } Log.Write("HidHide yanıt vermedi"); return null; }
            if (p.ExitCode != 0) { Log.Write($"HidHide hata {p.ExitCode}: {errTask.Result.Trim()}"); return null; }
            return outTask.Result;
        }
        catch (Exception ex) { Log.Write("HidHide: " + ex.Message); return null; }
    }
}
