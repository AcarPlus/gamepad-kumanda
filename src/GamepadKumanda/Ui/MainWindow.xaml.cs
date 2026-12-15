using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using GamepadKumanda.Core;

namespace GamepadKumanda.Ui;

public partial class MainWindow : Window
{
    private readonly App _app;
    private bool _running;
    private bool _loading;
    private PadButton _selButton = PadButton.A;
    private readonly List<(PadButton b, ComboBox box, Border row)> _bindingRows = [];
    private List<Option<PadAction>> _actions = [];

    private sealed record Option<T>(T Value, string Name) { public override string ToString() => Name; }

    public MainWindow(App app)
    {
        _app = app;
        InitializeComponent();
        BuildBindings();
        BuildMouse();
        LoadFromSettings();
        Pad.ButtonClicked += SelectButton;
        SelectButton(PadButton.A);
        DetachShadow(PadCard);
        SourceInitialized += (_, _) => RoundCorners();
        StateChanged += (_, _) => Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        Loaded += (_, _) => PlayEntrance();
        IsVisibleChanged += (_, _) => UpdateRunning();
        StateChanged += (_, _) => UpdateRunning();
        var ver = typeof(App).Assembly.GetName().Version?.ToString(3);
        VersionText.Text = $"Sürüm {ver} · Ayarlar ve günlük: %APPDATA%\\GamepadKumanda";
        SideVersion.Text = $"sürüm {ver}";
    }

    // =========================================================== Kumanda
    private void BuildBindings()
    {
        _actions = Enum.GetValues<PadAction>()
            .Select(a => new Option<PadAction>(a, ActionInfo.Name(a))).ToList();
        SelAction.ItemsSource = _actions;
        SelAction.DisplayMemberPath = "Name";
        SelAction.SelectedValuePath = "Value";
        foreach (var b in ActionInfo.BindableButtons)
        {
            var box = new ComboBox { ItemsSource = _actions, DisplayMemberPath = "Name", SelectedValuePath = "Value" };
            box.SelectionChanged += (_, _) =>
            {
                if (_loading || box.SelectedValue is not PadAction a) return;
                _app.UpdateSettings(s => s.Bindings[b] = a);
                if (b == _selButton) ShowSelected();
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var glyph = PadGlyph.Create(b, 30);
            glyph.Margin = new Thickness(0, 0, 12, 0);
            var name = new TextBlock { Text = ActionInfo.ButtonName(b), FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(name, 1); Grid.SetColumn(box, 2);
            g.Children.Add(glyph); g.Children.Add(name); g.Children.Add(box);
            var row = new Border { Child = g, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 10, 6), CornerRadius = new CornerRadius(18), Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent };
            row.MouseLeftButtonDown += (_, _) => SelectButton(b);
            _bindingRows.Add((b, box, row));
            BindingRows.Children.Add(row);
        }
    }

    private void SelectButton(PadButton b)
    {
        _selButton = b;
        Pad.Select(b);
        foreach (var (rb, _, row) in _bindingRows)
        {
            bool on = rb == b;
            row.Background = on ? (Brush)FindResource("AccentSoftBrush") : Brushes.Transparent;
            row.BorderBrush = on ? (Brush)FindResource("AccentBrush") : Brushes.Transparent;
        }
        ShowSelected();
    }

    private void ShowSelected()
    {
        _loading = true;
        SelGlyph.Content = PadGlyph.Create(_selButton, 34);
        SelName.Text = ActionInfo.ButtonName(_selButton);
        var a = _app.Settings.ActionFor(_selButton);
        SelAction.SelectedValue = a;
        SelHint.Text = a == PadAction.None ? "Bu tuş komut modunda hiçbir şey yapmaz."
            : ActionInfo.Repeats(a) ? "Basılı tutunca tekrar eder."
            : ActionInfo.Holds(a) ? "Basılı tuttuğun sürece basılı kalır; sürüklemek için kullanabilirsin."
            : "Bir kez basınca çalışır.";
        _loading = false;
    }

    private void SelAction_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || SelAction.SelectedValue is not PadAction a) return;
        var b = _selButton;
        _app.UpdateSettings(s => s.Bindings[b] = a);
        _loading = true;
        foreach (var (rb, box, _) in _bindingRows) if (rb == b) box.SelectedValue = a;
        _loading = false;
        ShowSelected();
    }

    // =========================================================== Fare
    private ComboBox LeftStickBox = null!, RightStickBox = null!;
    private Slider SpeedSlider = null!, CurveSlider = null!, DeadSlider = null!, ScrollSlider = null!;

    private void BuildMouse()
    {
        var roles = Enum.GetValues<StickRole>().Select(r => new Option<StickRole>(r, ActionInfo.StickName(r))).ToList();
        LeftStickBox = new ComboBox { ItemsSource = roles, DisplayMemberPath = "Name", SelectedValuePath = "Value", Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        RightStickBox = new ComboBox { ItemsSource = roles, DisplayMemberPath = "Name", SelectedValuePath = "Value", Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        LeftStickBox.SelectionChanged += (_, _) => { if (!_loading && LeftStickBox.SelectedValue is StickRole r) _app.UpdateSettings(s => s.LeftStick = r); Pad.SetStickRoles(_app.Settings.LeftStick, _app.Settings.RightStick); };
        RightStickBox.SelectionChanged += (_, _) => { if (!_loading && RightStickBox.SelectedValue is StickRole r) _app.UpdateSettings(s => s.RightStick = r); Pad.SetStickRoles(_app.Settings.LeftStick, _app.Settings.RightStick); };
        StickRows.Children.Add(Row("Sol çubuk (L3)", LeftStickBox));
        StickRows.Children.Add(Row("Sağ çubuk (R3)", RightStickBox));

        SpeedSlider = AddSlider("İmleç hızı", 300, 4000, v => $"{v:0}", v => _app.UpdateSettings(s => s.PointerSpeed = v));
        CurveSlider = AddSlider("İvme eğrisi", 1, 3.5, v => $"{v:0.0}", v => _app.UpdateSettings(s => s.PointerCurve = v));
        DeadSlider = AddSlider("Ölü bölge", 0.05, 0.4, v => $"%{v * 100:0}", v => _app.UpdateSettings(s => s.Deadzone = v));
        ScrollSlider = AddSlider("Kaydırma hızı", 200, 4000, v => $"{v / 120:0.0} çentik/sn", v => _app.UpdateSettings(s => s.ScrollSpeed = v));
    }

    private Grid Row(string label, FrameworkElement control)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var t = new TextBlock { Text = label, Style = (Style)FindResource("Label"), Foreground = (Brush)FindResource("TextBrush") };
        Grid.SetColumn(control, 1);
        g.Children.Add(t); g.Children.Add(control);
        return g;
    }

    private Slider AddSlider(string label, double min, double max, Func<double, string> fmt, Action<double> apply)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        var t = new TextBlock { Text = label, Style = (Style)FindResource("Label"), Foreground = (Brush)FindResource("TextBrush") };
        var s = new Slider { Minimum = min, Maximum = max, SmallChange = (max - min) / 50, LargeChange = (max - min) / 10 };
        var v = new TextBlock { Style = (Style)FindResource("Label"), HorizontalAlignment = HorizontalAlignment.Right };
        s.ValueChanged += (_, e) => { v.Text = fmt(e.NewValue); if (!_loading) apply(e.NewValue); };
        Grid.SetColumn(s, 1); Grid.SetColumn(v, 2);
        g.Children.Add(t); g.Children.Add(s); g.Children.Add(v);
        MouseRows.Children.Add(g);
        return s;
    }

    // =========================================================== Genel
    private void LoadFromSettings()
    {
        _loading = true;
        var s = _app.Settings;
        foreach (var (b, box, _) in _bindingRows) box.SelectedValue = s.ActionFor(b);
        LeftStickBox.SelectedValue = s.LeftStick;
        RightStickBox.SelectedValue = s.RightStick;
        Pad.SetLayout(s.PadLayout);
        Pad.SetStickRoles(s.LeftStick, s.RightStick);
        (s.PadLayout == PadLayout.DualSense ? LayoutDualSense : LayoutXbox).IsChecked = true;
        ApplyLayoutTexts();
        SpeedSlider.Value = s.PointerSpeed; CurveSlider.Value = s.PointerCurve; DeadSlider.Value = s.Deadzone; ScrollSlider.Value = s.ScrollSpeed;
        AutoStart.IsChecked = Autostart.IsEnabled();
        UpdateAdminRun();
        TapToggle.IsChecked = s.TapToggles;
        HideGames.IsChecked = s.HideFromGames;
        UpdateHideText();
        Osd.IsChecked = s.ShowOsd;
        IdleOff.Value = s.IdleOffMinutes; IdleOffText.Text = IdleText(s.IdleOffMinutes);
        _loading = false;
    }

    private void RestartTask_Click(object sender, RoutedEventArgs e)
    {
        var cmd = System.IO.Path.Combine(AppContext.BaseDirectory, "kumanda-yenile-gorev.cmd");
        if (!System.IO.File.Exists(cmd)) { MessageBox.Show(this, "kumanda-yenile-gorev.cmd bulunamadı.", "Navi", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(cmd) { UseShellExecute = true, Verb = "runas" })?.WaitForExit(30000);
            UpdateHideText();
        }
        catch { /* kullanıcı UAC'yi iptal etti */ }
    }

    private void UpdateAdminRun()
    {
        bool installed = AdminMode.TaskInstalled;
        AdminRun.IsChecked = installed;
        AdminRun.IsEnabled = AdminMode.RunningInstalled || AdminMode.SelfElevated || installed;
        AdminRunText.Text =
            !AdminRun.IsEnabled ? "Yalnız kurulu sürümde (Başlat menüsündeki Navi) açılabilir."
            : installed && AdminMode.SelfElevated ? "Açık: Navi yönetici olarak çalışıyor; fare ve tuşlar yönetici olarak açılan programlara da ulaşır."
            : installed && !AdminMode.CopyCurrent ? "Açık ama yönetici kopyası eski, Navi şu an normal yetkiyle çalışıyor. Güncellemek için anahtarı kapatıp yeniden aç."
            : installed ? "Açık: Navi bir sonraki açılışta yönetici olarak çalışır."
            : "Windows, yönetici olarak açılan programlara normal programların fare ve tuşlarını iletmez. Açınca bir kez UAC onayı istenir; sonra Navi her açılışta sormadan yönetici olarak çalışır.";
    }

    private void AdminRun_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        bool on = AdminRun.IsChecked == true;
        string? err;
        Cursor = System.Windows.Input.Cursors.Wait;
        try { err = _app.SetAdminMode(on); }
        finally { Cursor = null; }
        if (err != null) MessageBox.Show(this, err, "Navi", MessageBoxButton.OK, MessageBoxImage.Warning);
        if (!_app.Quitting) UpdateAdminRun();
    }

    private void UpdateHideText()
    {
        RestartTaskButton.Visibility = GameHider.Installed && !GameHider.RestartTaskInstalled ? Visibility.Visible : Visibility.Collapsed;
        HideGamesText.Text = !GameHider.Installed
            ? "Bunun için HidHide ve ViGEmBus sürücüleri kurulu olmalı (ücretsiz, Nefarius)."
            : "Gerçek kumanda gizlenir, oyunlar onun yerine sanal bir Xbox kumandası görür. Komut modu kapalıyken her şey aynen geçer, açıkken oyuna hiçbir tuş gitmez. Uygulama kapanınca kumanda yeniden görünür.";
    }

    private static string IdleText(int m) => m == 0 ? "Hiç" : $"{m} dk";

    private void IdleOff_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IdleOffText == null) return;
        int m = (int)e.NewValue;
        IdleOffText.Text = IdleText(m);
        if (!_loading) _app.UpdateSettings(s => s.IdleOffMinutes = m);
    }

    private void General_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        if (sender == AutoStart)
        {
            try { Autostart.Set(AutoStart.IsChecked == true); }
            catch (Exception ex) { Log.Write("Başlangıç: " + ex.Message); }
            AutoStart.IsChecked = Autostart.IsEnabled();
            return;
        }
        _app.UpdateSettings(s =>
        {
            s.TapToggles = TapToggle.IsChecked == true;
            s.ShowOsd = Osd.IsChecked == true;
            s.HideFromGames = HideGames.IsChecked == true;
        });
        if (sender == HideGames) { _app.UpdateHiding(); UpdateHideText(); }
    }

    private void Defaults_Click(object sender, RoutedEventArgs e)
    {
        var d = new AppSettings();
        _app.UpdateSettings(s =>
        {
            s.Bindings = AppSettings.DefaultBindings();
            s.LeftStick = d.LeftStick; s.RightStick = d.RightStick;
            s.PointerSpeed = d.PointerSpeed; s.PointerCurve = d.PointerCurve; s.Deadzone = d.Deadzone; s.ScrollSpeed = d.ScrollSpeed;
            s.TapToggles = d.TapToggles; s.IdleOffMinutes = d.IdleOffMinutes; s.ShowOsd = d.ShowOsd; s.HideFromGames = d.HideFromGames;
        });
        LoadFromSettings();
        _app.UpdateHiding();
        ShowSelected();
    }

    // =========================================================== Pencere
    private void UpdateRunning()
    {
        bool run = IsVisible && WindowState != WindowState.Minimized;
        if (run == _running) return;
        _running = run;
        // Kumanda çizimi ekranın kendi kare saatiyle güncellenir (60 Hz); 33 ms'lik zamanlayıcı Windows'ta 47 ms'ye yuvarlanıyordu
        if (run) CompositionTarget.Rendering += OnRendering; else CompositionTarget.Rendering -= OnRendering;
        _tickLast = 0;
    }

    private void OnRendering(object? sender, EventArgs e) => Tick();

    /// <summary>Gölgeyi kartın arkasına ayrı bir katman olarak taşır: kartın içi (canlı kumanda çizimi) değiştikçe gölge yeniden hesaplanmaz.</summary>
    private static void DetachShadow(Border card)
    {
        if (card.Parent is not Panel parent || card.Effect == null) return;
        int i = parent.Children.IndexOf(card);
        parent.Children.RemoveAt(i);
        var shadow = new Border
        {
            Background = card.Background, CornerRadius = card.CornerRadius, Effect = card.Effect,
            IsHitTestVisible = false, CacheMode = new BitmapCache(),
        };
        card.Effect = null;
        var host = new Grid { Margin = card.Margin };
        card.Margin = new Thickness(0);
        host.Children.Add(shadow);
        host.Children.Add(card);
        parent.Children.Insert(i, host);
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int size);

    /// <summary>Windows 11'de pencere köşelerini sistem yuvarlar (gölge ve kenar çizgisiyle birlikte).</summary>
    private void RoundCorners()
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        int round = 2;                                  // DWMWCP_ROUND
        try { DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int)); } catch { }
        int dark = 1;                                   // DWMWA_USE_IMMERSIVE_DARK_MODE: pencere çerçevesi de koyu
        try { DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)); } catch { }
    }

    private long _tickLast, _tickN, _tickBad; private double _tickMax, _tickSum;
    private void Tick()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_tickLast != 0 && IsVisible && _tickN >= 0)
        {
            double gap = (now - _tickLast) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            _tickSum += gap; if (gap > _tickMax) _tickMax = gap; if (gap > 34) _tickBad++;
            if (++_tickN == 600)
            {
                Log.Write($"Arayüz: kare aralığı ort {_tickSum / _tickN:0.0} ms, en uzun {_tickMax:0} ms, >34 ms: {_tickBad}, render katmanı {System.Windows.Media.RenderCapability.Tier >> 16}");
                _tickN = 0; _tickSum = 0; _tickMax = 0; _tickBad = 0;
            }
        }
        _tickLast = now;
        var p = _app.Pad.Latest;
        Pad.Update(p, (p.Buttons & Engine.Combo) == Engine.Combo);
    }

    public void SetConnection(bool connected)
    {
        ConnText.Text = connected ? "Kumanda bağlı" : "Kumanda bağlı değil";
        ConnText.Foreground = (Brush)FindResource(connected ? "TextBrush" : "DimBrush");
        ConnDot.Fill = (Brush)FindResource(connected ? "OkBrush" : "WarnBrush");
    }

    private bool _modeActive;

    /// <summary>Kumanda düzenine bağlı yazılar: giriş metni, birleşim, tuş adları.</summary>
    private void ApplyLayoutTexts()
    {
        PadIntro.Text = $"Uygulama normalde kumandaya hiç karışmaz; oyunlar etkilenmez. {ActionInfo.ComboText()} tuşlarına birlikte basınca komut modu açılır. Çizimdeki bir tuşa tıklayıp ne yapacağını seç.";
        if (!_modeActive) ModeSub.Text = ActionInfo.ComboText();
        foreach (var (b, _, row) in _bindingRows)
        {
            var g = (Grid)row.Child;
            var glyph = PadGlyph.Create(b, 30);
            glyph.Margin = new Thickness(0, 0, 12, 0);
            g.Children.RemoveAt(0);
            g.Children.Insert(0, glyph);
            ((TextBlock)g.Children[1]).Text = ActionInfo.ButtonName(b);
        }
    }

    private void Layout_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var layout = LayoutDualSense.IsChecked == true ? PadLayout.DualSense : PadLayout.Xbox;
        _app.UpdateSettings(s => s.PadLayout = layout);
        ActionInfo.Layout = layout;
        Pad.SetLayout(layout);
        Pad.Select(_selButton);
        ApplyLayoutTexts();
        ShowSelected();
    }

    public void SetMode(bool active, bool locked)
    {
        ModeText.Text = active ? (locked ? "Komut modu açık" : "Komut modu (basılı)") : "Komut modu kapalı";
        _modeActive = active;
        ModeSub.Text = active ? "Kumanda bilgisayarı yönetiyor" : ActionInfo.ComboText();
        ModeSub.Foreground = active ? new SolidColorBrush(Color.FromArgb(0xD0, 0xFF, 0xFF, 0xFF)) : (Brush)FindResource("FaintBrush");
        ModeIcon.Foreground = active ? Brushes.White : (Brush)FindResource("DimBrush");
        ModePill.Background = active ? (Brush)FindResource("AccentGradient") : (Brush)FindResource("TileBrush");
        ModePill.BorderBrush = Brushes.Transparent;
    }

    // Menüdeki düğmeler ve sayfalar aynı sırada (menü düğmesi i → sayfa i)
    private List<RadioButton> NavItems => NavPanel.Children.OfType<RadioButton>().ToList();

    public void SelectTab(int idx)
    {
        var navs = NavItems;
        navs[Math.Clamp(idx, 0, navs.Count - 1)].IsChecked = true;
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (Pages == null) return;
        var pages = Pages.Children.OfType<ScrollViewer>().ToList();
        int idx = NavItems.IndexOf((RadioButton)sender);
        for (int i = 0; i < pages.Count; i++) pages[i].Visibility = i == idx ? Visibility.Visible : Visibility.Collapsed;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Pages.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        PagesT.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
    }

    private void TopBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; return; }
        try { DragMove(); } catch { }
    }
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Hide();

    /// <summary>Alt+F4 (ya da kumandadaki "Pencereyi kapat") pencereyi kapatmasın, tepsiye gizlesin.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_app.Quitting) { e.Cancel = true; Hide(); }
        base.OnClosing(e);
    }
    private void Quit_Click(object sender, RoutedEventArgs e) => _app.Quit();
    private void ModePill_Click(object sender, MouseButtonEventArgs e) => _app.ToggleLocked();

    private void PlayEntrance()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Body.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
        PagesT.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease });
    }
}
