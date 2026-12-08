using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GamepadKumanda.Core;

namespace GamepadKumanda.Ui;

/// <summary>Tuşun küçük simgesi: yüz tuşları seçili düzene göre (Xbox harfi ya da DualSense şekli), d-pad oku, Görünüm / Menü.</summary>
public static class PadGlyph
{
    private static readonly Brush Fill = Frozen(new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xEE, 0xF2, 0xF6), 90));
    private static readonly Brush Stroke = Frozen(new SolidColorBrush(Color.FromRgb(0xD3, 0xDC, 0xE5)));
    private static readonly Brush Ink = Frozen(new SolidColorBrush(PadView.Cross));

    private static Brush Frozen(Brush b) { b.Freeze(); return b; }

    public static FrameworkElement Create(PadButton b, double size = 30)
    {
        bool face = b is PadButton.A or PadButton.B or PadButton.X or PadButton.Y;
        var box = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(face ? size / 2 : size * 0.36),
            Background = Fill, BorderBrush = Stroke, BorderThickness = new Thickness(1),
        };
        double k = size / 30.0;
        if (face)
        {
            box.Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(PadView.FaceGlyph(b, ActionInfo.Layout)), Stroke = Ink, StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform, Width = 11 * k, Height = 11 * k,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            return box;
        }
        if (b is PadButton.LB or PadButton.RB)
        {
            box.Child = new TextBlock
            {
                Text = ActionInfo.ButtonName(b), FontSize = 10.5 * k, FontWeight = FontWeights.SemiBold,
                Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            return box;
        }
        string glyph = b switch
        {
            PadButton.DpadUp => "", PadButton.DpadDown => "", PadButton.DpadLeft => "", PadButton.DpadRight => "",
            PadButton.Start => "", PadButton.Back => "", _ => "",
        };
        box.Child = new TextBlock
        {
            Text = glyph, FontFamily = (FontFamily)Application.Current.Resources["IconFont"], FontSize = 12 * k,
            Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        return box;
    }
}
