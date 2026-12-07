using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using GamepadKumanda.Core;

namespace GamepadKumanda.Ui;

/// <summary>
/// Kumandanın canlı çizimi (Xbox ya da DualSense düzeni, beyaz gövde, logosuz): basılan tuşlar yumuşakça dolar,
/// çubuklar hareket eder, atanabilir tuşlara tıklanınca <see cref="ButtonClicked"/> çalışır.
/// </summary>
public sealed class PadView : Canvas
{
    // Yüz tuşu simge rengi (PadGlyph de kullanır): sade gri, basılınca beyaz
    public static readonly Color Cross = Color.FromRgb(0x5E, 0x6C, 0x7A);
    private static readonly Color Hot = Color.FromRgb(0x0F, 0xAF, 0xD8);
    private static readonly Color ComboHot = Color.FromRgb(0xFF, 0x5C, 0x93);
    private static readonly Color Ink = Color.FromRgb(0x7A, 0x88, 0x96);
    private static readonly Brush KeyFill = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF1, 0xF4, 0xF8), 90);
    private static readonly Brush KeyStroke = new SolidColorBrush(Color.FromRgb(0xC6, 0xD0, 0xDA));
    private static readonly Brush HoverStroke = new SolidColorBrush(Color.FromRgb(0x9F, 0xB0, 0xC0));
    private static readonly Brush InkBrush = new SolidColorBrush(Ink);
    private static readonly Brush Mark = new SolidColorBrush(Color.FromRgb(0x8C, 0x99, 0xA6));

    private readonly Dictionary<PadButton, Shape> _keys = [];
    private readonly Dictionary<PadButton, TextBlock> _labels = [];
    private readonly Dictionary<PadButton, Path> _glyphs = [];
    private readonly Dictionary<PadButton, bool> _state = [];
    private readonly TranslateTransform _ls = new(), _rs = new();
    private readonly ScaleTransform _lt = new(1, 0), _rt = new(1, 0);
    private TextBlock _lsLabel = null!, _rsLabel = null!;
    private Shape _light = null!;
    private DropShadowEffect _lightGlow = null!;
    private PadButton _selected;
    private StickRole _leftRole, _rightRole;
    private Color? _lightColor;

    public event Action<PadButton>? ButtonClicked;

    public PadLayout Layout { get; private set; } = PadLayout.Xbox;

    static PadView()
    {
        KeyFill.Freeze(); KeyStroke.Freeze(); HoverStroke.Freeze(); InkBrush.Freeze(); Mark.Freeze();
    }

    private const double Mid = 280;
    private static readonly string BodyPath = "M 280.0,33.7 C 320.8,33.7 373.9,34.3 402.5,34.3 C 431.1,34.3 440.1,32.8 451.5,33.7 C 462.9,34.6 466.1,37.8 470.7,39.9 C 475.3,42.0 476.7,43.0 479.4,46.1 C 482.1,49.2 483.5,53.3 486.8,58.5 C 490.1,63.7 495.2,69.9 499.2,77.1 C 503.2,84.3 507.5,93.6 511.0,101.9 C 514.5,110.2 517.6,118.4 520.3,126.7 C 523.0,135.0 525.1,143.2 527.1,151.5 C 529.1,159.8 530.8,168.0 532.1,176.3 C 533.5,184.6 534.3,192.8 535.2,201.1 C 536.1,209.4 536.9,215.6 537.6,225.9 C 538.3,236.2 539.2,251.7 539.5,263.1 C 539.8,274.5 540.1,283.8 539.5,294.1 C 538.9,304.4 537.3,315.8 535.8,325.1 C 534.2,334.4 532.0,343.7 530.2,349.9 C 528.4,356.1 527.4,358.2 525.2,362.3 C 523.0,366.4 520.7,370.6 517.2,374.7 C 513.7,378.8 508.4,384.0 504.2,387.1 C 500.0,390.2 496.4,391.9 491.8,393.3 C 487.2,394.8 481.4,395.9 476.9,395.8 C 472.3,395.7 468.6,395.6 464.5,392.7 C 460.4,389.8 456.2,384.2 452.1,378.4 C 448.0,372.6 443.8,365.8 439.7,358.0 C 435.6,350.2 431.4,341.1 427.3,331.9 C 423.2,322.7 419.0,311.2 414.9,302.8 C 410.8,294.4 407.6,286.8 402.5,281.5 C 397.4,276.2 392.8,273.0 384.0,271.0 C 375.2,269.0 367.3,269.6 350.0,269.3 C 332.7,269.0 303.3,269.3 280.0,269.3 C 256.7,269.3 227.3,269.0 210.0,269.3 C 192.7,269.6 184.8,269.0 176.0,271.0 C 167.2,273.0 162.7,276.2 157.5,281.5 C 152.3,286.8 149.2,294.4 145.1,302.8 C 141.0,311.2 136.8,322.7 132.7,331.9 C 128.6,341.1 124.4,350.2 120.3,358.0 C 116.2,365.8 112.0,372.6 107.9,378.4 C 103.8,384.2 99.6,389.8 95.5,392.7 C 91.4,395.6 87.6,395.7 83.1,395.8 C 78.5,395.9 72.8,394.8 68.2,393.3 C 63.7,391.9 60.0,390.2 55.8,387.1 C 51.6,384.0 46.3,378.8 42.8,374.7 C 39.3,370.6 37.0,366.4 34.8,362.3 C 32.6,358.2 31.6,356.1 29.8,349.9 C 28.0,343.7 25.8,334.4 24.2,325.1 C 22.6,315.8 21.1,304.4 20.5,294.1 C 19.9,283.8 20.2,274.5 20.5,263.1 C 20.8,251.7 21.7,236.2 22.4,225.9 C 23.1,215.6 23.9,209.4 24.8,201.1 C 25.7,192.8 26.5,184.6 27.9,176.3 C 29.2,168.0 30.9,159.8 32.9,151.5 C 34.9,143.2 37.0,135.0 39.7,126.7 C 42.4,118.4 45.5,110.2 49.0,101.9 C 52.5,93.6 56.8,84.3 60.8,77.1 C 64.8,69.9 69.9,63.7 73.2,58.5 C 76.5,53.3 77.9,49.2 80.6,46.1 C 83.3,43.0 84.6,42.0 89.3,39.9 C 94.0,37.8 97.1,34.6 108.5,33.7 C 119.9,32.8 128.9,34.3 157.5,34.3 C 186.1,34.3 239.2,33.7 280.0,33.7 Z";

    public PadView()
    {
        Width = 560; Height = 404;
        Build();
    }

    /// <summary>Düzeni değiştirir ve çizimi baştan kurar (seçili tuş, çubuk görevleri ve ışık rengi korunur).</summary>
    public void SetLayout(PadLayout layout)
    {
        if (layout == Layout) return;
        Layout = layout;
        Build();
    }

    private void Build()
    {
        Children.Clear(); _keys.Clear(); _labels.Clear(); _glyphs.Clear(); _state.Clear();
        bool ps = Layout == PadLayout.DualSense;
        var (lt, rt) = ActionInfo.TriggerNames(Layout);

        // Tetikler ve omuz tuşları gövdenin arkasından üstte görünür
        AddTrigger(96, 0, _lt, lt);
        AddTrigger(384, 0, _rt, rt);
        AddKey(new Rectangle { Width = 108, Height = 30, RadiusX = 13, RadiusY = 13 }, 80, 16, PadButton.LB, ActionInfo.ButtonName(PadButton.LB, Layout));
        AddKey(new Rectangle { Width = 108, Height = 30, RadiusX = 13, RadiusY = 13 }, 372, 16, PadButton.RB, ActionInfo.ButtonName(PadButton.RB, Layout));

        // Gövde: aşağı doğru hafif gri, kenarlarda yumuşak iç gölge
        var geo = Geometry.Parse(BodyPath);
        Children.Add(new Path
        {
            Data = geo,
            Fill = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromRgb(0xFF, 0xFF, 0xFF), 0), new(Color.FromRgb(0xFA, 0xFB, 0xFD), 0.5), new(Color.FromRgb(0xE9, 0xEE, 0xF3), 1),
            }, 90),
            Stroke = new SolidColorBrush(Color.FromRgb(0xD3, 0xDB, 0xE3)),
            StrokeThickness = 1.4,
            Effect = new DropShadowEffect { BlurRadius = 46, ShadowDepth = 14, Direction = 270, Opacity = 0.17, Color = Color.FromRgb(0x1E, 0x3A, 0x55) },
        });
        if (ps)
        {
            // DualSense: çubukların çevresindeki iç gövde biraz daha koyu (gerçekte siyah; burada yumuşak gri)
            Children.Add(new Path
            {
                Data = Geometry.Parse("M 168,118 C 220,112 340,112 392,118 C 428,160 440,226 418,262 C 400,272 160,272 142,262 C 120,226 132,160 168,118 Z"),
                Fill = new LinearGradientBrush(Color.FromRgb(0xE7, 0xEC, 0xF1), Color.FromRgb(0xDC, 0xE3, 0xEA), 90),
                Stroke = new SolidColorBrush(Color.FromRgb(0xD3, 0xDB, 0xE3)), StrokeThickness = 1, Clip = geo, IsHitTestVisible = false,
            });
        }
        Children.Add(new Path
        {
            Data = geo, Clip = geo, IsHitTestVisible = false, StrokeThickness = 16,
            Stroke = new LinearGradientBrush(Color.FromArgb(0x10, 0x60, 0x78, 0x90), Color.FromArgb(0x48, 0x60, 0x78, 0x90), 90),
            Effect = new BlurEffect { Radius = 14 },
        });
        // Tutamakların ön yüz kıvrımı (ince çizgiler)
        var seam = new SolidColorBrush(Color.FromArgb(0xC0, 0xDD, 0xE4, 0xEB));
        foreach (var d in new[]
        {
            "M 60,214 C 70,262 88,304 104,336 C 112,352 116,366 118,378",
            "M 500,214 C 490,262 472,304 456,336 C 448,352 444,366 442,378",
        })
            Children.Add(new Path { Data = Geometry.Parse(d), Stroke = seam, StrokeThickness = 1.5, IsHitTestVisible = false, Clip = geo });
        // Üstten vuran parlama
        Children.Add(new Path
        {
            Data = Geometry.Parse("M 110,40 C 160,38 220,42 280,42 C 340,42 400,38 450,40 C 470,42 482,50 488,62 C 450,54 380,52 280,54 C 180,52 110,54 72,62 C 78,50 90,42 110,40 Z"),
            Fill = new SolidColorBrush(Color.FromArgb(0xD0, 0xFF, 0xFF, 0xFF)), IsHitTestVisible = false,
        });

        if (ps) BuildDualSense(); else BuildXbox();

        SetStickRoles(_leftRole, _rightRole);
        if (_lightColor != null) SetLightbar(_lightColor);
        foreach (var b in _keys.Keys) Paint(b, false, false);
    }

    /// <summary>Xbox düzeni: sol çubuk üstte, d-pad altta; yüz tuşları Y / X / B / A; ortada yuvarlak ana tuş.</summary>
    private void BuildXbox()
    {
        AddStick(140, 128, _ls, PadButton.LeftThumb, out _lsLabel);
        AddDpad(212, 212);
        AddStick(352, 212, _rs, PadButton.RightThumb, out _rsLabel);

        foreach (var (b, x, y) in new[] { (PadButton.Y, 422.0, 92.0), (PadButton.B, 460.0, 128.0), (PadButton.A, 422.0, 164.0), (PadButton.X, 384.0, 128.0) })
            AddFace(x, y, b, FaceGlyph(b, PadLayout.Xbox));

        // Görünüm / Menü: küçük yuvarlak tuşlar; altlarında süs paylaş tuşu
        AddSmallRound(Mid - 46, 122, PadButton.Back, "M -4,-1.5 L 1,-1.5 L 1,3.5 L -4,3.5 Z M -1,-1.5 L -1,-4 L 4,-4 L 4,1 L 1,1");
        AddSmallRound(Mid + 46, 122, PadButton.Start, "M -4,-3 L 4,-3 M -4,0 L 4,0 M -4,3 L 4,3");
        Children.Add(Shadow(new Rectangle { Width = 26, Height = 14, RadiusX = 7, RadiusY = 7 }, Mid - 13, 145));
        Children.Add(Place(new Rectangle { Width = 26, Height = 14, RadiusX = 7, RadiusY = 7, Fill = KeyFill, Stroke = KeyStroke, StrokeThickness = 1.1 }, Mid - 13, 145));
        Children.Add(Place(new Path { Data = Geometry.Parse("M 0,4 L 0,7 L 10,7 L 10,4 M 5,6 L 5,0 M 3,2 L 5,0 L 7,2"), Stroke = Mark, StrokeThickness = 1.2, IsHitTestVisible = false, StrokeLineJoin = PenLineJoin.Round }, Mid - 5, 148.5));

        // Ana tuş: logosuz yuvarlak; çevresindeki halka ışık rengini taşır
        _lightGlow = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 0, Color = Hot, Opacity = 0.95 };
        _light = new Ellipse { Width = 40, Height = 40, Fill = KeyFill, Stroke = new SolidColorBrush(Hot), StrokeThickness = 3.4, Effect = _lightGlow, IsHitTestVisible = false };
        Children.Add(Place(_light, Mid - 20, 52));
        Children.Add(Place(new Ellipse { Width = 18, Height = 18, Stroke = Mark, StrokeThickness = 1.6, IsHitTestVisible = false }, Mid - 9, 63));
    }

    /// <summary>DualSense düzeni: d-pad üstte, iki çubuk altta yan yana; üçgen / daire / çarpı / kare; ortada dokunmatik yüzey.</summary>
    private void BuildDualSense()
    {
        AddDpad(112, 131);
        foreach (var (b, x, y) in new[] { (PadButton.Y, 448.0, 94.5), (PadButton.B, 488.0, 131.0), (PadButton.A, 448.0, 167.5), (PadButton.X, 408.0, 131.0) })
            AddFace(x, y, b, FaceGlyph(b, PadLayout.DualSense));

        // Dokunmatik yüzey ve iki yanındaki ışık şeridi
        var pad = Geometry.Parse("M 190,40 L 370,40 C 378,40 382,44 382,52 L 376,104 C 374,116 366,122 352,122 L 208,122 C 194,122 186,116 184,104 L 178,52 C 178,44 182,40 190,40 Z");
        Children.Add(Place(new Path { Data = pad, Fill = new SolidColorBrush(Color.FromArgb(0x30, 0x1E, 0x3A, 0x55)), Effect = new BlurEffect { Radius = 6 }, IsHitTestVisible = false }, 0, 3));
        Children.Add(new Path { Data = pad, Fill = new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xF2, 0xF5, 0xF8), 90), Stroke = KeyStroke, StrokeThickness = 1.2, IsHitTestVisible = false });
        _lightGlow = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 0, Color = Hot, Opacity = 0.95 };
        _light = new Path
        {
            Data = Geometry.Parse("M 178,54 L 184,104 C 186,114 192,120 202,122 M 382,54 L 376,104 C 374,114 368,120 358,122"),
            Stroke = new SolidColorBrush(Hot), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Effect = _lightGlow, IsHitTestVisible = false,
        };
        Children.Add(_light);

        // Create / Options: dokunmatik yüzeyin iki yanında dik küçük tuşlar
        AddPill(Mid - 118, 62, PadButton.Back);
        AddPill(Mid + 118, 62, PadButton.Start);
        Children.Add(Place(new Path { Data = Geometry.Parse("M 0,4 L 2,0 M 4,4 L 4,-1 M 8,4 L 6,0"), Stroke = Mark, StrokeThickness = 1.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false }, Mid - 122, 40));
        Children.Add(Place(new Path { Data = Geometry.Parse("M 0,0 L 8,0 M 0,3 L 8,3 M 0,6 L 8,6"), Stroke = Mark, StrokeThickness = 1.2, IsHitTestVisible = false }, Mid + 114, 40));

        // Hoparlör delikleri, ortadaki logosuz ana tuş ve mikrofon tuşu: süs
        for (int r = 0; r < 2; r++)
            for (int c = 0; c < 6; c++)
                Children.Add(Place(new Ellipse { Width = 3.4, Height = 3.4, Fill = Mark, Opacity = 0.7, IsHitTestVisible = false }, Mid - 21 + c * 7.6 + (r == 1 ? 3.8 : 0), 134 + r * 6));
        Children.Add(Shadow(new Ellipse { Width = 22, Height = 22 }, Mid - 11, 196));
        Children.Add(Place(new Ellipse { Width = 22, Height = 22, Fill = KeyFill, Stroke = KeyStroke, StrokeThickness = 1.1 }, Mid - 11, 196));
        Children.Add(Place(new Rectangle { Width = 22, Height = 6, RadiusX = 3, RadiusY = 3, Fill = KeyFill, Stroke = KeyStroke, StrokeThickness = 1 }, Mid - 11, 228));

        AddStick(191.6, 207, _ls, PadButton.LeftThumb, out _lsLabel);
        AddStick(368.4, 207, _rs, PadButton.RightThumb, out _rsLabel);
    }

    /// <summary>Yüz tuşunun simgesi (merkezi 0,0; yaklaşık ±7): Xbox'ta ince harf, DualSense'te şekil.</summary>
    public static string FaceGlyph(PadButton b, PadLayout layout) => (layout, b) switch
    {
        (PadLayout.DualSense, PadButton.Y) => "M 0,-6.5 L 6.5,5 L -6.5,5 Z",
        (PadLayout.DualSense, PadButton.B) => "M -6.5,0 A 6.5,6.5 0 1 1 6.5,0 A 6.5,6.5 0 1 1 -6.5,0 Z",
        (PadLayout.DualSense, PadButton.A) => "M -5.5,-5.5 L 5.5,5.5 M 5.5,-5.5 L -5.5,5.5",
        (PadLayout.DualSense, PadButton.X) => "M -5.5,-5.5 L 5.5,-5.5 L 5.5,5.5 L -5.5,5.5 Z",
        (_, PadButton.Y) => "M -5,-6 L 0,-0.5 L 5,-6 M 0,-0.5 L 0,6.5",
        (_, PadButton.B) => "M -4,-6.5 L -4,6.5 L 2,6.5 C 5.6,6.5 5.6,0.3 2,0.3 L -4,0.3 M -1,-6.5 L 1.5,-6.5 C 4.4,-6.5 4.4,0.3 1.5,0.3",
        (_, PadButton.A) => "M -6,5.5 L 0,-6 L 6,5.5 M -2.6,5.5 L 0,0.6 L 2.6,5.5",
        _ => "M -5,-5 L 5,5 M 5,-5 L -5,5",
    };

    private static T Place<T>(T e, double x, double y) where T : UIElement
    {
        SetLeft(e, x); SetTop(e, y);
        return e;
    }

    /// <summary>Tuşun altına düşen yumuşak gölge (tuşlar gövdeden hafif kabarık görünsün).</summary>
    private static Shape Shadow(Shape s, double x, double y)
    {
        s.Fill = new SolidColorBrush(Color.FromArgb(0x30, 0x1E, 0x3A, 0x55));
        s.Effect = new BlurEffect { Radius = 5 };
        s.IsHitTestVisible = false;
        return Place(s, x, y + 2.5);
    }

    private void AddTrigger(double x, double y, ScaleTransform fill, string label)
    {
        Children.Add(Place(new Rectangle { Width = 80, Height = 36, RadiusX = 16, RadiusY = 16, Fill = KeyFill, Stroke = KeyStroke, StrokeThickness = 1 }, x, y));
        var bar = new Rectangle
        {
            Width = 80, Height = 36, RadiusX = 16, RadiusY = 16, Fill = new SolidColorBrush(Color.FromArgb(0xD0, Hot.R, Hot.G, Hot.B)),
            RenderTransformOrigin = new Point(0.5, 1), RenderTransform = fill,
        };
        Children.Add(Place(bar, x, y));
        Children.Add(Place(new TextBlock { Text = label, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = InkBrush, Width = 80, TextAlignment = TextAlignment.Center, IsHitTestVisible = false }, x, y + 4));
    }

    private void AddKey(Shape s, double x, double y, PadButton b, string? label)
    {
        s.Fill = KeyFill; s.Stroke = KeyStroke; s.StrokeThickness = 1.2;
        Children.Add(Place(s, x, y));
        _keys[b] = s;
        _state[b] = false;
        Hook(s, b);
        if (label != null)
        {
            var t = Place(new TextBlock { Text = label, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = InkBrush, Width = s.Width, TextAlignment = TextAlignment.Center, IsHitTestVisible = false }, x, y + 3);
            Children.Add(t);
            _labels[b] = t;
        }
    }

    /// <summary>Küçük yuvarlak tuş ve içindeki ince simge (Xbox Görünüm / Menü).</summary>
    private void AddSmallRound(double cx, double cy, PadButton b, string glyph)
    {
        const double r = 12;
        Children.Add(Shadow(new Ellipse { Width = r * 2, Height = r * 2 }, cx - r, cy - r));
        AddKey(new Ellipse { Width = r * 2, Height = r * 2 }, cx - r, cy - r, b, null);
        var g = Place(new Path
        {
            Data = Geometry.Parse(glyph), Stroke = InkBrush, StrokeThickness = 1.2, IsHitTestVisible = false,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        }, cx, cy);
        Children.Add(g);
        _glyphs[b] = g;
    }

    /// <summary>Dik hap biçimli küçük tuş (DualSense Create / Options).</summary>
    private void AddPill(double cx, double cy, PadButton b)
    {
        const double w = 12, h = 26;
        Children.Add(Shadow(new Rectangle { Width = w, Height = h, RadiusX = w / 2, RadiusY = w / 2 }, cx - w / 2, cy - h / 2));
        AddKey(new Rectangle { Width = w, Height = h, RadiusX = w / 2, RadiusY = w / 2 }, cx - w / 2, cy - h / 2, b, null);
    }

    private void AddDpad(double cx, double cy)
    {
        const double arm = 43, half = 14.5, r = 7;
        var cross = new CombinedGeometry(GeometryCombineMode.Union,
            new RectangleGeometry(new Rect(-arm, -half, arm * 2, half * 2), r, r),
            new RectangleGeometry(new Rect(-half, -arm, half * 2, arm * 2), r, r));
        Children.Add(Place(new Path { Data = cross, Fill = new SolidColorBrush(Color.FromArgb(0x34, 0x1E, 0x3A, 0x55)), Effect = new BlurEffect { Radius = 6 }, IsHitTestVisible = false }, cx, cy + 3));
        double inner = arm - half + 10;
        AddKey(new Rectangle { Width = half * 2, Height = inner, RadiusX = r, RadiusY = r }, cx - half, cy - arm, PadButton.DpadUp, null);
        AddKey(new Rectangle { Width = half * 2, Height = inner, RadiusX = r, RadiusY = r }, cx - half, cy + arm - inner, PadButton.DpadDown, null);
        AddKey(new Rectangle { Width = inner, Height = half * 2, RadiusX = r, RadiusY = r }, cx - arm, cy - half, PadButton.DpadLeft, null);
        AddKey(new Rectangle { Width = inner, Height = half * 2, RadiusX = r, RadiusY = r }, cx + arm - inner, cy - half, PadButton.DpadRight, null);
        // Ortadaki parça iç çizgileri örter; hafif çukur görünsün
        Children.Add(Place(new Rectangle { Width = 30, Height = 30, Fill = new SolidColorBrush(Color.FromRgb(0xF9, 0xFA, 0xFC)), IsHitTestVisible = false }, cx - 15, cy - 15));
        Children.Add(Place(new Ellipse { Width = 14, Height = 14, Fill = new RadialGradientBrush(Color.FromRgb(0xEC, 0xF0, 0xF4), Color.FromRgb(0xF9, 0xFA, 0xFC)), IsHitTestVisible = false }, cx - 7, cy - 7));
        // Kollardaki küçük oklar
        foreach (var (dx, dy, rot) in new[] { (0.0, -1.0, 0.0), (0.0, 1.0, 180.0), (-1.0, 0.0, 270.0), (1.0, 0.0, 90.0) })
        {
            var a = new Path
            {
                Data = Geometry.Parse("M 0,4.5 L 4.5,0 L 9,4.5 Z"), Fill = new SolidColorBrush(Color.FromRgb(0xB8, 0xC4, 0xD0)), IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(rot),
            };
            Children.Add(Place(a, cx - 4.5 + dx * 29, cy - 2.25 + dy * 29));
        }
    }

    private void AddFace(double cx, double cy, PadButton b, string glyph)
    {
        const double r = 17.5;
        Children.Add(Shadow(new Ellipse { Width = r * 2, Height = r * 2 }, cx - r, cy - r));
        var e = new Ellipse { Width = r * 2, Height = r * 2 };
        AddKey(e, cx - r, cy - r, b, null);
        var g = Place(new Path
        {
            Data = Geometry.Parse(glyph), Stroke = InkBrush, StrokeThickness = 1.7, IsHitTestVisible = false,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        }, cx, cy);
        Children.Add(g);
        _glyphs[b] = g;
    }

    private void AddStick(double cx, double cy, TranslateTransform move, PadButton press, out TextBlock label)
    {
        // Gövdedeki yuva
        Children.Add(Place(new Ellipse
        {
            Width = 80, Height = 80, Stroke = KeyStroke, StrokeThickness = 1,
            Fill = new RadialGradientBrush(Color.FromRgb(0xE2, 0xE8, 0xEE), Color.FromRgb(0xF0, 0xF3, 0xF7)) { GradientOrigin = new Point(0.5, 0.7) },
        }, cx - 40, cy - 40));
        Children.Add(Shadow(new Ellipse { Width = 68, Height = 68, RenderTransform = move }, cx - 34, cy - 34));
        // Tırtıklı dış halka
        Children.Add(Place(new Ellipse
        {
            Width = 68, Height = 68, Fill = KeyFill, Stroke = new SolidColorBrush(Color.FromRgb(0xCF, 0xD8, 0xE1)), StrokeThickness = 7,
            StrokeDashArray = [0.3, 0.55], RenderTransform = move, IsHitTestVisible = false,
        }, cx - 34, cy - 34));
        Children.Add(Place(new Ellipse { Width = 68, Height = 68, Stroke = KeyStroke, StrokeThickness = 1, RenderTransform = move, IsHitTestVisible = false }, cx - 34, cy - 34));
        var cap = new Ellipse
        {
            Width = 47, Height = 47, Fill = CapFill(), Stroke = KeyStroke, StrokeThickness = 1.2, RenderTransform = move,
        };
        Children.Add(Place(cap, cx - 23.5, cy - 23.5));
        Children.Add(Place(new Ellipse
        {
            Width = 28, Height = 28, Stroke = new SolidColorBrush(Color.FromArgb(0x90, 0xDD, 0xE4, 0xEB)), StrokeThickness = 1.2,
            RenderTransform = move, IsHitTestVisible = false,
        }, cx - 14, cy - 14));
        _keys[press] = cap; _state[press] = false;
        label = Place(new TextBlock { FontSize = 11, Foreground = InkBrush, Width = 100, TextAlignment = TextAlignment.Center, IsHitTestVisible = false }, cx - 50, cy + 43);
        Children.Add(label);
    }

    private static Brush CapFill() =>
        new RadialGradientBrush(Color.FromRgb(0xEE, 0xF2, 0xF6), Color.FromRgb(0xFF, 0xFF, 0xFF)) { GradientOrigin = new Point(0.5, 0.3), Center = new Point(0.5, 0.45) };

    private void Hook(Shape s, PadButton b)
    {
        if (!ActionInfo.BindableButtons.Contains(b)) return;
        s.Cursor = Cursors.Hand;
        s.ToolTip = ActionInfo.ButtonName(b, Layout);
        s.MouseLeftButtonUp += (_, e) => { ButtonClicked?.Invoke(b); e.Handled = true; };
        s.MouseEnter += (_, _) => { if (!_state[b] && b != _selected) s.Stroke = HoverStroke; };
        s.MouseLeave += (_, _) => Paint(b, _state[b], false);
    }

    /// <summary>Ayarlar sayfasında seçili tuşu çerçeveyle gösterir.</summary>
    public void Select(PadButton b)
    {
        var old = _selected;
        _selected = b;
        if (old != PadButton.None && _keys.ContainsKey(old)) Paint(old, _state[old], false);
        if (b != PadButton.None && _keys.ContainsKey(b)) Paint(b, _state[b], false);
    }

    public void SetStickRoles(StickRole left, StickRole right)
    {
        _leftRole = left; _rightRole = right;
        _lsLabel.Text = left == StickRole.None ? "" : ActionInfo.StickName(left);
        _rsLabel.Text = right == StickRole.None ? "" : ActionInfo.StickName(right);
    }

    /// <summary>Ana tuş halkasını (Xbox) ya da ışık şeridini (DualSense) verilen renge boyar (null = varsayılan buz mavisi).</summary>
    public void SetLightbar(Color? c)
    {
        _lightColor = c;
        var col = c ?? Hot;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        if (_light.Stroke is SolidColorBrush { IsFrozen: false } sb) sb.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(col, TimeSpan.FromMilliseconds(400)) { EasingFunction = ease });
        else _light.Stroke = new SolidColorBrush(col);
        _lightGlow.BeginAnimation(DropShadowEffect.ColorProperty, new ColorAnimation(col, TimeSpan.FromMilliseconds(400)) { EasingFunction = ease });
    }

    public void Update(PadSnapshot p, bool comboHeld)
    {
        foreach (var b in _keys.Keys.ToList())
        {
            bool down = p.Has(b);
            if (_state[b] == down) continue;
            _state[b] = down;
            Paint(b, down, comboHeld && (b & Engine.Combo) != 0);
        }
        if (comboHeld) foreach (var b in new[] { PadButton.LB, PadButton.RB, PadButton.LeftThumb, PadButton.RightThumb }) Paint(b, true, true);
        _lt.ScaleY = p.LT / 255.0; _rt.ScaleY = p.RT / 255.0;
        _ls.X = p.LX / 32768.0 * 8; _ls.Y = -p.LY / 32768.0 * 8;
        _rs.X = p.RX / 32768.0 * 8; _rs.Y = -p.RY / 32768.0 * 8;
    }

    private void Paint(PadButton b, bool down, bool combo)
    {
        var s = _keys[b];
        var c = combo ? ComboHot : Hot;
        _labels.TryGetValue(b, out var lbl);
        _glyphs.TryGetValue(b, out var gl);
        if (down)
        {
            s.Fill = new SolidColorBrush(c);
            s.Stroke = new SolidColorBrush(c);
            s.Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Direction = 270, Color = c, Opacity = 0.55 };
            if (lbl != null) lbl.Foreground = Brushes.White;
            if (gl != null) gl.Stroke = Brushes.White;
            if (s.RenderTransform is not TranslateTransform)
            {
                var st = new ScaleTransform(1, 1);
                s.RenderTransformOrigin = new Point(0.5, 0.5);
                s.RenderTransform = st;
                var a = new DoubleAnimation(0.88, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 } };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        }
        else
        {
            bool sel = b == _selected;
            s.Fill = b is PadButton.LeftThumb or PadButton.RightThumb ? CapFill() : KeyFill;
            s.Stroke = sel ? new SolidColorBrush(Hot) : KeyStroke;
            s.StrokeThickness = sel ? 2.4 : 1.2;
            s.Effect = sel ? new DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Color = Hot, Opacity = 0.55 } : null;
            if (lbl != null) lbl.Foreground = sel ? new SolidColorBrush(Hot) : InkBrush;
            if (gl != null) gl.Stroke = sel ? new SolidColorBrush(Hot) : InkBrush;
        }
    }
}
