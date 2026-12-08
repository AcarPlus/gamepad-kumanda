namespace GamepadKumanda.Core;

[Flags]
public enum PadButton : ushort
{
    None = 0,
    DpadUp = 0x0001, DpadDown = 0x0002, DpadLeft = 0x0004, DpadRight = 0x0008,
    Start = 0x0010, Back = 0x0020, LeftThumb = 0x0040, RightThumb = 0x0080,
    LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000,
}

/// <summary>Bir anlık gamepad durumu (XInput değerleri).</summary>
public readonly record struct PadSnapshot(PadButton Buttons, byte LT, byte RT, short LX, short LY, short RX, short RY)
{
    public bool Has(PadButton b) => (Buttons & b) == b;
}

public enum PadAction
{
    None,
    LeftClick, RightClick, MiddleClick,
    VolumeUp, VolumeDown, Mute,
    PlayPause, NextTrack, PrevTrack,
    Enter, Escape, Backspace, Space, ArrowUp, ArrowDown, ArrowLeft, ArrowRight,
    TouchKeyboard, StartMenu, TaskView, BrowserBack, BrowserForward, ShowDesktop, Fullscreen,
    CloseWindow, DisplayToggle, HdrToggle,
}

public enum StickRole { None, Mouse, Scroll }

/// <summary>Çizimde ve tuş adlarında kullanılan kumanda düzeni.</summary>
public enum PadLayout { Xbox, DualSense }

public static class ActionInfo
{
    public static string Name(PadAction a) => a switch
    {
        PadAction.None => "Yok",
        PadAction.LeftClick => "Sol tık",
        PadAction.RightClick => "Sağ tık",
        PadAction.MiddleClick => "Orta tık",
        PadAction.VolumeUp => "Sesi aç",
        PadAction.VolumeDown => "Sesi kıs",
        PadAction.Mute => "Sesi kapat / aç",
        PadAction.PlayPause => "Oynat / duraklat",
        PadAction.NextTrack => "Sonraki parça",
        PadAction.PrevTrack => "Önceki parça",
        PadAction.Enter => "Enter",
        PadAction.Escape => "Esc",
        PadAction.Backspace => "Geri sil",
        PadAction.Space => "Boşluk",
        PadAction.ArrowUp => "Yukarı ok",
        PadAction.ArrowDown => "Aşağı ok",
        PadAction.ArrowLeft => "Sol ok",
        PadAction.ArrowRight => "Sağ ok",
        PadAction.TouchKeyboard => "Ekran klavyesi",
        PadAction.StartMenu => "Başlat menüsü",
        PadAction.TaskView => "Görev görünümü",
        PadAction.BrowserBack => "Geri (tarayıcı)",
        PadAction.BrowserForward => "İleri (tarayıcı)",
        PadAction.ShowDesktop => "Masaüstünü göster",
        PadAction.Fullscreen => "Tam ekran (F11)",
        PadAction.CloseWindow => "Pencereyi kapat (Alt+F4)",
        PadAction.DisplayToggle => "Ekran: yalnız bilgisayar ⇄ genişlet",
        PadAction.HdrToggle => "HDR aç / kapat",
        _ => a.ToString()
    };

    /// <summary>Basılı tutulunca tekrar eden eylemler.</summary>
    public static bool Repeats(PadAction a) => a is PadAction.VolumeUp or PadAction.VolumeDown
        or PadAction.ArrowUp or PadAction.ArrowDown or PadAction.ArrowLeft or PadAction.ArrowRight or PadAction.Backspace;

    /// <summary>Basılı tutma süresince basılı kalan eylemler (sürükleme için).</summary>
    public static bool Holds(PadAction a) => a is PadAction.LeftClick or PadAction.RightClick or PadAction.MiddleClick;

    public static string StickName(StickRole r) => r switch
    {
        StickRole.Mouse => "Fare", StickRole.Scroll => "Kaydırma", _ => "Yok"
    };

    /// <summary>Seçili kumanda düzeni (tuş adları buna göre).</summary>
    public static PadLayout Layout { get; set; } = PadLayout.Xbox;

    public static string ButtonName(PadButton b) => ButtonName(b, Layout);

    public static string ButtonName(PadButton b, PadLayout layout) => (b, layout) switch
    {
        (PadButton.DpadUp, _) => "D-pad yukarı", (PadButton.DpadDown, _) => "D-pad aşağı",
        (PadButton.DpadLeft, _) => "D-pad sol", (PadButton.DpadRight, _) => "D-pad sağ",
        (PadButton.A, PadLayout.DualSense) => "Çarpı", (PadButton.B, PadLayout.DualSense) => "Daire",
        (PadButton.X, PadLayout.DualSense) => "Kare", (PadButton.Y, PadLayout.DualSense) => "Üçgen",
        (PadButton.A, _) => "A", (PadButton.B, _) => "B", (PadButton.X, _) => "X", (PadButton.Y, _) => "Y",
        (PadButton.Start, PadLayout.DualSense) => "Options", (PadButton.Back, PadLayout.DualSense) => "Create",
        (PadButton.Start, _) => "Menü", (PadButton.Back, _) => "Görünüm",
        (PadButton.LB, PadLayout.DualSense) => "L1", (PadButton.RB, PadLayout.DualSense) => "R1",
        (PadButton.LeftThumb, PadLayout.DualSense) => "L3", (PadButton.RightThumb, PadLayout.DualSense) => "R3",
        (PadButton.LB, _) => "LB", (PadButton.RB, _) => "RB", (PadButton.LeftThumb, _) => "LS", (PadButton.RightThumb, _) => "RS",
        _ => b.ToString()
    };

    /// <summary>Tetiklerin adı (sol, sağ).</summary>
    public static (string Left, string Right) TriggerNames(PadLayout layout) => layout == PadLayout.DualSense ? ("L2", "R2") : ("LT", "RT");

    /// <summary>Komut modu birleşimi, düzene göre (ör. "LB + RB + LS + RS").</summary>
    public static string ComboText(string sep = " + ") => string.Join(sep, new[] { PadButton.LB, PadButton.RB, PadButton.LeftThumb, PadButton.RightThumb }.Select(ButtonName));

    public static string LayoutName(PadLayout l) => l == PadLayout.DualSense ? "DualSense (PS5)" : "Xbox";

    /// <summary>
    /// Komut modunda atanabilen tuşlar. LB/RB birleşimin de parçası: bırakılınca çalışır, birleşime karıştıysa çalışmaz (L3/R3 atanamaz).
    /// </summary>
    public static readonly PadButton[] BindableButtons =
    [
        PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight,
        PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.Start, PadButton.Back,
        PadButton.LB, PadButton.RB,
    ];

    /// <summary>Birleşimin parçası olan atanabilir tuşlar (bırakılınca çalışır).</summary>
    public static bool FiresOnRelease(PadButton b) => b is PadButton.LB or PadButton.RB;
}
