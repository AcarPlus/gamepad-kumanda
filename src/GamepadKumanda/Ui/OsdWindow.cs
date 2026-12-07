using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace GamepadKumanda.Ui;

/// <summary>
/// Ekranın altında beliren, odak çalmayan, tıklamayı geçiren bildirim. Kısa notlar 1,6 sn görünür;
/// kalıcı not (<see cref="SetSticky"/>, ör. komut modu açıkken) kaldırılana kadar durur, kısa notlar bitince ona döner.
/// </summary>
public sealed class OsdWindow : Window
{
    private readonly TextBlock _icon, _title, _sub;
    private readonly Border _card, _swatch;
    private readonly TranslateTransform _move = new();
    private readonly DispatcherTimer _hide;
    private (string Glyph, string Title, string Sub)? _sticky;
    private readonly DispatcherTimer _keepTop;
    private string? _lastTitle;

    public OsdWindow()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; Topmost = true; ShowActivated = false; Focusable = false;
        SizeToContent = SizeToContent.WidthAndHeight; ResizeMode = ResizeMode.NoResize;

        _icon = new TextBlock { FontFamily = (FontFamily)Application.Current.Resources["IconFont"], FontSize = 20, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var iconWrap = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(21), Background = (Brush)Application.Current.Resources["AccentGradient"], Child = _icon, Margin = new Thickness(0, 0, 14, 0) };
        _title = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = (Brush)Application.Current.Resources["TextBrush"], FontFamily = (FontFamily)Application.Current.Resources["DisplayFont"] };
        _sub = new TextBlock { FontSize = 12, Foreground = (Brush)Application.Current.Resources["DimBrush"], Margin = new Thickness(0, 2, 0, 0) };
        _swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, BorderBrush = Brushes.White, BorderThickness = new Thickness(2.5), Effect = (Effect)Application.Current.Resources["LiftShadow"] };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 170 };
        text.Children.Add(_title); text.Children.Add(_sub);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(iconWrap); row.Children.Add(text); row.Children.Add(_swatch);
        _card = new Border
        {
            Child = row, Padding = new Thickness(12, 12, 22, 12), CornerRadius = new CornerRadius(33), Margin = new Thickness(24),
            Background = new SolidColorBrush(Color.FromArgb(0xF5, 0x1B, 0x21, 0x29)),
            BorderBrush = (Brush)Application.Current.Resources["LineBrush"], BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = 0.45, Color = Colors.Black },
            RenderTransform = _move, Opacity = 0,
        };
        Content = _card;
        _hide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
        _hide.Tick += (_, _) =>
        {
            _hide.Stop();
            if (_sticky is { } s) Display(s.Glyph, s.Title, s.Sub, null, false);
            else FadeOut();
        };
        // Oyunlar da "en üstte" olabiliyor; kalıcı not dururken saniyede bir öne al
        _keepTop = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _keepTop.Tick += (_, _) => { if (_sticky != null && IsVisible) BringToTop(); else _keepTop.Stop(); };
    }

    private void BringToTop()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (h != 0) SetWindowPos(h, -1 /* HWND_TOPMOST */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE|NOMOVE|NOACTIVATE */);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var h = new WindowInteropHelper(this).Handle;
        int ex = GetWindowLong(h, -20);
        SetWindowLong(h, -20, ex | 0x08000000 /*NOACTIVATE*/ | 0x00000020 /*TRANSPARENT*/ | 0x00000080 /*TOOLWINDOW*/);
    }

    /// <summary>Kaldırılana kadar duran not (ör. "Komut modu açık").</summary>
    public void SetSticky(string glyph, string title, string subtitle)
    {
        _sticky = (glyph, title, subtitle);
        if (!_hide.IsEnabled) Display(glyph, title, subtitle, null, false);
        _keepTop.Start();
    }

    /// <summary>Kalıcı notu kaldırır (o an kısa bir not görünüyorsa o bitince kapanır).</summary>
    public void ClearSticky()
    {
        if (_sticky == null) return;
        _sticky = null;
        if (!_hide.IsEnabled && IsVisible) FadeOut();
    }

    /// <summary>Kısa not: 1,6 sn sonra kalıcı nota döner ya da kaybolur.</summary>
    public void Show(string glyph, string title, string subtitle, Color? swatch = null) => Display(glyph, title, subtitle, swatch, true);

    private void Display(string glyph, string title, string subtitle, Color? swatch, bool brief)
    {
        _icon.Text = glyph; _title.Text = title; _sub.Text = subtitle;
        _sub.Visibility = string.IsNullOrEmpty(subtitle) ? Visibility.Collapsed : Visibility.Visible;
        _swatch.Visibility = swatch.HasValue ? Visibility.Visible : Visibility.Collapsed;
        if (swatch.HasValue) _swatch.Background = new SolidColorBrush(swatch.Value);

        bool wasHidden = !IsVisible || _card.Opacity < 0.05;
        bool sameTitle = !wasHidden && _lastTitle == title;
        _lastTitle = title;
        if (!IsVisible) base.Show();
        BringToTop();
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        Left = wa.Left + (wa.Width - ActualWidth) / 2;
        Top = wa.Bottom - ActualHeight - 30;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        if (wasHidden)
        {
            _card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            _move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(26, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } });
        }
        else if (sameTitle)
            _card.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(100)));
        else
        {
            _card.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(100)));
            var pulse = new DoubleAnimation(-4, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease };
            _move.BeginAnimation(TranslateTransform.YProperty, pulse);
        }
        _hide.Stop();
        if (brief) _hide.Start();
    }

    private void FadeOut()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease };
        a.Completed += (_, _) => { if (_card.Opacity < 0.05) Hide(); };
        _card.BeginAnimation(OpacityProperty, a);
        _move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(nint h, int i);
    [DllImport("user32.dll")] private static extern int SetWindowLong(nint h, int i, int v);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint flags);
}
