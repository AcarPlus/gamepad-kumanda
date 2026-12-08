using System.Windows;
using System.Windows.Media;
using GamepadKumanda.Core;
using GamepadKumanda.Ui;
using Forms = System.Windows.Forms;

namespace GamepadKumanda;

public partial class App : Application
{
    private const string MutexName = "GamepadKumanda.TekKopya";
    private const string ShowEventName = "GamepadKumanda.Goster";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private readonly object _settingsGate = new();
    private Forms.NotifyIcon? _tray;
    private Forms.ToolStripMenuItem? _modeItem;
    private MainWindow? _window;
    private OsdWindow? _osd;

    public AppSettings Settings { get; private set; } = new();
    public Engine Engine { get; private set; } = null!;
    public PadService Pad { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;

        if (args.Length >= 2 && args[0] == "--goruntu") { Snapshot(args[1], args.Length >= 3 ? int.Parse(args[2]) : 0, args.Length >= 4 ? int.Parse(args[3]) : 0, args.Length >= 5 ? args[4] : null); return; }

        _mutex = new Mutex(true, MutexName, out bool first);
        if (!first)
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
            Shutdown();
            return;
        }
        Autostart.MigrateLegacy();
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        new Thread(() => { while (_showEvent.WaitOne()) Dispatcher.BeginInvoke(ShowWindow); }) { IsBackground = true }.Start();

        DispatcherUnhandledException += (_, ex) => { Log.Write("UI hata: " + ex.Exception); ex.Handled = true; };

        Settings = AppSettings.Load();
        ActionInfo.Layout = Settings.PadLayout;
        Engine = new Engine(Settings.Clone(), new ActionOutput(a => Dispatcher.BeginInvoke(() => OnAppAction(a))));
        Engine.ModeChanged += (active, reason) => Dispatcher.BeginInvoke(() => OnModeChanged(active, reason));
        Pad = new PadService(Engine, () => Settings);
        Pad.ConnectionChanged += c => Dispatcher.BeginInvoke(() => OnConnection(c));
        GamepadKumanda.Native.InputSender.Blocked += who => Dispatcher.BeginInvoke(() =>
        {
            Log.Write("Tuş/fare yönetici olarak çalışan programa ulaşmaz: " + who);
            Osd("", "Bu program yönetici olarak çalışıyor", "Fare ve tuşlar ona ulaşmaz; ses, HDR, masaüstü ve görev görünümü çalışır");
        });

        _osd = new OsdWindow();
        CreateTray();
        // Önceki oturum çöktüyse kumanda gizli kalmış olabilir: bağlanınca yeniden gizlenir, ayar kapalıysa hemen görünür olsun
        if (GameHider.Installed) GameHider.Disable();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { if (Pad.Hidden) GameHider.Disable(); };
        Pad.Start();
        Log.Write("Başladı " + string.Join(' ', args));

        if (!args.Contains("--tray")) ShowWindow();
    }

    // ---------- Ayarlar ----------
    public void UpdateSettings(Action<AppSettings> change)
    {
        lock (_settingsGate)
        {
            var s = Settings.Clone();
            change(s);
            s.Normalize();
            Settings = s;
            Engine.UpdateSettings(s.Clone());
        }
        // Kaydırıcı sürüklerken her adımda diske yazmamak için kısa gecikmeyle kaydet
        _saveTimer ??= new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(400), System.Windows.Threading.DispatcherPriority.Background, (_, _) => FlushSettings(), Dispatcher);
        _saveTimer.Stop(); _saveTimer.Start();
    }

    private System.Windows.Threading.DispatcherTimer? _saveTimer;

    private void FlushSettings()
    {
        _saveTimer?.Stop();
        try { Settings.Save(); } catch (Exception ex) { Log.Write("Kaydetme: " + ex.Message); }
    }

    private void OnAppAction(PadAction a)
    {
        if (a == PadAction.HdrToggle)
        {
            // Ekran birkaç yüz ms kararabilir; arayüzü bekletmemek için arka planda
            Task.Run(() =>
            {
                bool? on = null;
                try { on = GamepadKumanda.Native.Hdr.Toggle(); } catch (Exception ex) { Log.Write("HDR: " + ex.Message); }
                Log.Write("HDR: " + (on switch { true => "açıldı", false => "kapandı", _ => "HDR destekli ekran bulunamadı" }));
                Dispatcher.BeginInvoke(() => Osd("", on switch { true => "HDR açık", false => "HDR kapalı", _ => "HDR değiştirilemedi" },
                    on == null ? "HDR destekleyen ekran bulunamadı" : ""));
            });
            return;
        }
        if (a is PadAction.VolumeUp or PadAction.VolumeDown or PadAction.Mute)
        {
            if (SystemVolume.Read() is { } v)
                Osd(v.Muted ? "" : "", v.Muted ? "Ses kapalı" : $"Ses %{Math.Round(v.Level * 100)}", "");
            return;
        }
        if (a == PadAction.DisplayToggle)
        {
            try
            {
                bool extended = DisplayMode.Toggle();
                Osd("", extended ? "Ekran: genişlet" : "Ekran: yalnız bilgisayar", extended ? "Tüm ekranlar açık" : "Yalnız ana ekran açık");
            }
            catch (Exception ex) { Log.Write("Ekran modu: " + ex.Message); }
            return;
        }
    }

    // ---------- Mod ----------
    public void ToggleLocked() => Engine.SetLocked(!Engine.Locked);

    private void OnModeChanged(bool active, ModeReason reason)
    {
        Log.Write($"Komut modu {(active ? "açık" : "kapalı")} ({reason}), öndeki: {Foreground.Describe()}");
        _window?.SetMode(active, Engine.Locked);
        if (_modeItem != null) _modeItem.Checked = Engine.Locked;
        if (_tray != null) _tray.Text = active ? "Navi — komut modu açık" : "Navi — beklemede";
        string sub = reason switch
        {
            ModeReason.ComboHold => "Bırakınca kapanır",
            ModeReason.ComboTap or ModeReason.Manual => active ? $"Kapatmak için {ActionInfo.ComboText("+")} birleşimine kısa bas" : "Gamepad serbest",
            ModeReason.Idle => "Hareketsizlik nedeniyle kapandı",
            ModeReason.Disconnected => "Gamepad bağlantısı koptu",
            _ => "",
        };
        // Komut modu açılınca ve kapanınca kısa bildirim
        if (active)
        {
            Osd("", reason == ModeReason.ComboHold ? "Komut modu (basılı)" : "Komut modu açık", sub);   // kısa uyarı yeter, ekranda kalmasın
        }
        else
        {
            _osd?.ClearSticky();
            Osd("", "Komut modu kapalı", sub);
        }
    }

    /// <summary>Kumanda bağlanınca (ayar açıksa) gerçek kumandayı gizler; ayar kapanınca gizlemeyi kaldırır.</summary>
    public void UpdateHiding()
    {
        if (!GameHider.Installed) return;
        bool want = Settings.HideFromGames, connected = Pad.Connected;
        // Kopunca gizleme sürer: kumanda yeniden bağlanırken oyunlar gerçeğini yakalamasın
        if (want && !connected) return;
        Task.Run(() =>
        {
            lock (_hideGate)
            try
            {
                if (want)
                {
                    var ids = GameHider.Enable();
                    Pad.Hidden = ids is { Count: > 0 };
                    if (ids is { Count: 0 }) Log.Write("Gizlenecek gerçek kumanda bulunamadı; oyunlar kumandayı doğrudan görüyor");
                    if (Pad.Hidden && !GameHider.RestartOnce(ids!))
                        Dispatcher.BeginInvoke(() => Osd("", "Kumandayı bir kez çıkarıp tak", "Önceden açık programlar (Stremio, Steam) kumandayı bırakmadı"));
                }
                else
                {
                    Pad.Hidden = false;
                    Thread.Sleep(50);   // sanal kumanda çıkarılsın
                    GameHider.Disable();
                }
            }
            catch (Exception ex) { Log.Write("Gizleme: " + ex); }
        });
    }
    private readonly object _hideGate = new();

    private void OnConnection(bool c)
    {
        UpdateHiding();
        _window?.SetConnection(c);
        Osd("", c ? "Gamepad bağlandı" : "Gamepad bağlantısı koptu", c ? "Komut modu: " + ActionInfo.ComboText("+") : "");
    }

    private void Osd(string glyph, string title, string sub, Color? swatch = null)
    {
        if (!Settings.ShowOsd || _osd == null) return;
        try { _osd.Show(glyph, title, sub, swatch); } catch (Exception ex) { Log.Write("OSD: " + ex.Message); }
    }

    // ---------- Pencere / tepsi ----------
    public void ShowWindow()
    {
        if (_window == null)
        {
            _window = new MainWindow(this);
            _window.Closed += (_, _) => _window = null; // kapandıysa bir dahakine yenisi açılır
            _window.SetConnection(Pad.Connected);
            _window.SetMode(Engine.Active, Engine.Locked);
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void CreateTray()
    {
        System.Drawing.Icon icon;
        using (var s = GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico")).Stream)
            icon = new System.Drawing.Icon(s, new System.Drawing.Size(32, 32));
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Ayarları aç", null, (_, _) => ShowWindow());
        _modeItem = new Forms.ToolStripMenuItem("Komut modu (kilitli)") { CheckOnClick = false };
        _modeItem.Click += (_, _) => ToggleLocked();
        menu.Items.Add(_modeItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => Quit());
        _tray = new Forms.NotifyIcon { Icon = icon, Text = "Navi — beklemede", Visible = true, ContextMenuStrip = menu };
        _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) ShowWindow(); };
    }

    public bool Quitting { get; private set; }

    public void Quit()
    {
        Quitting = true;
        Engine.ForceOff(ModeReason.Manual);
        if (Pad.Hidden) { Pad.Hidden = false; GameHider.Disable(); }
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
        if (_saveTimer?.IsEnabled == true) FlushSettings();
        Pad.Dispose();
        Log.Write("Kapandı");
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _mutex?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }

    // ---------- Tanı ----------
    /// <summary>Pencereyi ekran dışında çizip PNG'ye kaydeder (odak çalmadan görsel kontrol).</summary>
    private void Snapshot(string png, int tab, int extraSeconds, string? profile)
    {
        Settings = AppSettings.Load();
        if (Enum.TryParse<PadLayout>(Environment.GetEnvironmentVariable("GK_DUZEN"), out var layout)) Settings.PadLayout = layout; // yalnız bellekte
        ActionInfo.Layout = Settings.PadLayout;
        Engine = new Engine(Settings.Clone(), new ActionOutput(_ => { }));
        Pad = new PadService(Engine, () => Settings);
        if (extraSeconds > 0) Pad.Start(); // ölçüm: gerçek kullanım gibi gamepad de okunur
        var w = new MainWindow(this) { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowInTaskbar = false };
        w.SetConnection(true);
        w.SelectTab(tab);
        w.Show();
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500 + extraSeconds * 1000) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            var root = (FrameworkElement)w.Content;
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(root);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using (var f = File.Create(png)) enc.Save(f);
            Shutdown();
        };
        t.Start();
    }

}
