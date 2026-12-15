using System.Text.Json;
using System.Text.Json.Serialization;

namespace GamepadKumanda.Core;

public sealed partial class AppSettings
{
    // Fare
    public double PointerSpeed { get; set; } = 1500;   // tam itişte piksel/sn
    public double PointerCurve { get; set; } = 2.0;    // ivme eğrisi (1 = doğrusal)
    public double Deadzone { get; set; } = 0.16;       // 0..0.5
    public double ScrollSpeed { get; set; } = 1100;    // tam itişte tekerlek birimi/sn (120 = bir çentik)

    public StickRole LeftStick { get; set; } = StickRole.Scroll;
    public StickRole RightStick { get; set; } = StickRole.Mouse;

    /// <summary>Çizim ve tuş adları için kumanda düzeni.</summary>
    public PadLayout PadLayout { get; set; } = PadLayout.Xbox;

    public Dictionary<PadButton, PadAction> Bindings { get; set; } = DefaultBindings();

    // Mod güvenliği
    public bool TapToggles { get; set; } = true;
    public int IdleOffMinutes { get; set; } = 5;

    // Genel
    public bool ShowOsd { get; set; } = true;

    /// <summary>Gerçek kumandayı oyunlardan gizle, oyunlara sanal kumanda ver (komut modunda oyun tuşları görmez).</summary>
    public bool HideFromGames { get; set; } = true;

    /// <summary>Ayar dosyası sürümü (yeni varsayılanları eski dosyalara bir kez eklemek için).</summary>
    public int SettingsVersion { get; set; }
    public const int CurrentVersion = 14;

    public static Dictionary<PadButton, PadAction> DefaultBindings() => new()
    {
        [PadButton.DpadUp] = PadAction.VolumeUp,
        [PadButton.DpadDown] = PadAction.VolumeDown,
        [PadButton.DpadLeft] = PadAction.PrevTrack,
        [PadButton.DpadRight] = PadAction.NextTrack,
        [PadButton.A] = PadAction.LeftClick,
        [PadButton.B] = PadAction.RightClick,
        [PadButton.X] = PadAction.None,
        [PadButton.Y] = PadAction.None,
        [PadButton.Start] = PadAction.DisplayToggle,
        [PadButton.Back] = PadAction.CloseWindow,
        [PadButton.LB] = PadAction.None,
        [PadButton.RB] = PadAction.TouchKeyboard,
    };

    public PadAction ActionFor(PadButton b) => Bindings.TryGetValue(b, out var a) ? a : PadAction.None;

    // ---- Kalıcılık ----
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = {
            new TolerantActionConverter(),
            new JsonStringEnumConverter() },
    };

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GamepadKumanda", "ayarlar.json");

    public static AppSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json);
                if (s != null)
                {
                    int was = s.SettingsVersion;
                    s.Normalize();
                    if (was != CurrentVersion)
                    {
                        // Eski sürüm yeni ayar dosyasını okuyamayabilir (bilmediği ad): göçten önceki hâli yedekte kalsın
                        try { if (was < CurrentVersion) File.Copy(path, Path.ChangeExtension(path, $".v{was}.yedek.json"), true); } catch { }
                        try { s.Save(path); } catch { /* göç bir dahaki açılışta yeniden yapılır */ }
                    }
                    return s;
                }
            }
        }
        catch { /* bozuk dosya: varsayılanlarla devam */ }
        return new AppSettings();
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, true);
    }

    public void Normalize()
    {
        PointerSpeed = Math.Clamp(PointerSpeed, 200, 5000);
        PointerCurve = Math.Clamp(PointerCurve, 1, 4);
        Deadzone = Math.Clamp(Deadzone, 0.02, 0.5);
        ScrollSpeed = Math.Clamp(ScrollSpeed, 120, 6000);
        IdleOffMinutes = Math.Clamp(IdleOffMinutes, 0, 120);
        if (!Enum.IsDefined(PadLayout)) PadLayout = PadLayout.Xbox;
        Bindings ??= DefaultBindings();
        foreach (var kv in DefaultBindings()) Bindings.TryAdd(kv.Key, PadAction.None);
        // v11: R1 / RB ekran klavyesini açar
        if (SettingsVersion < 11 && ActionFor(PadButton.RB) == PadAction.None) Bindings[PadButton.RB] = PadAction.TouchKeyboard;
        if (SettingsVersion < 2)
        {
            // v2: Alt+F4 ve ekran modu kısayolları boş tuşlara eklenir
            if (ActionFor(PadButton.Back) == PadAction.None) Bindings[PadButton.Back] = PadAction.CloseWindow;
            if (ActionFor(PadButton.Start) == PadAction.None) Bindings[PadButton.Start] = PadAction.DisplayToggle;
        }
        SettingsVersion = CurrentVersion;
    }

    public AppSettings Clone()
    {
        var c = (AppSettings)MemberwiseClone();
        c.Bindings = new Dictionary<PadButton, PadAction>(Bindings);
        return c;
    }
}

/// <summary>Eski/yeni sürümlerde olmayan eylem adlarını "Yok" sayar (ayar dosyası bozulmasın).</summary>

internal sealed class TolerantActionConverter : JsonConverter<PadAction>
{
    public override PadAction Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && Enum.TryParse<PadAction>(reader.GetString(), out var a)) return a;
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var n) && Enum.IsDefined((PadAction)n)) return (PadAction)n;
        return PadAction.None;
    }

    public override void Write(Utf8JsonWriter writer, PadAction value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}
