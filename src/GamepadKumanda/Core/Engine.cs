using GamepadKumanda.Native;

namespace GamepadKumanda.Core;

public interface IPadOutput
{
    void MoveMouse(int dx, int dy);
    void Scroll(int vertical, int horizontal);
    void MouseButton(MouseBtn button, bool down);
    void Perform(PadAction action);
}

public enum ModeReason { ComboTap, ComboHold, ComboRelease, Idle, FullscreenGame, Disconnected, Manual }

/// <summary>
/// Gamepad durumunu eylemlere çeviren saf mantık (donanım yok, test edilebilir).
/// Komut modu iki omuz tuşu + iki çubuk basışı (LB+RB+LS+RS / L1+R1+L3+R3) birleşimiyle açılır: kısa basış aç/kapa, basılı tutma geçici.
/// </summary>
public sealed class Engine(AppSettings settings, IPadOutput output)
{
    public const PadButton Combo = PadButton.LB | PadButton.RB | PadButton.LeftThumb | PadButton.RightThumb;
    public const double TapMaxMs = 450;
    public const double RepeatDelayMs = 380, RepeatIntervalMs = 70;

    private readonly object _gate = new();
    private AppSettings _s = settings;
    private readonly IPadOutput _out = output;

    private PadButton _prev;
    private PadButton _comboTainted;   // birleşim oluşurken basılı olan LB/RB: bırakılınca eylem çalışmaz
    private bool _comboDown, _comboUsed, _wasLockedAtComboStart;
    private double _comboStart;
    private bool _locked, _held;
    private double _lastActivity = double.NaN;
    private double _lastTick = double.NaN;
    private double _mx, _my, _sv, _sh;
    private readonly Dictionary<PadButton, double> _nextRepeat = [];
    private readonly Dictionary<PadButton, PadAction> _holding = [];

    public bool Active => _locked || _held;
    public bool Locked => _locked;
    public event Action<bool, ModeReason>? ModeChanged;
    /// <summary>Yeni basılan tuşlar (komut modu kapalıyken de; tuşlara tepki veren özellikler için).</summary>
    public event Action<PadButton>? ButtonsDown;

    public void UpdateSettings(AppSettings s) => _s = s;

    public void Tick(PadSnapshot pad, double now)
    {
        lock (_gate) TickCore(pad, now);
    }

    private void TickCore(PadSnapshot pad, double now)
    {
        double dt = double.IsNaN(_lastTick) ? 0 : Math.Clamp(now - _lastTick, 0, 50) / 1000.0;
        _lastTick = now;
        if (double.IsNaN(_lastActivity)) _lastActivity = now;
        var down = pad.Buttons & ~_prev;
        var up = _prev & ~pad.Buttons;
        if (down != PadButton.None) ButtonsDown?.Invoke(down);

        if (pad.Buttons != PadButton.None || StickMath.Magnitude(pad.LX, pad.LY, _s.Deadzone) > 0
            || StickMath.Magnitude(pad.RX, pad.RY, _s.Deadzone) > 0)
            _lastActivity = now;

        _comboTainted &= ~down;
        if ((pad.Buttons & Combo) == Combo) _comboTainted |= Combo;
        HandleCombo(pad, now);

        if (Active)
        {
            HandleButtons(pad, down, up, now);
            HandleSticks(pad, dt);
            if (_locked && !_held && _s.IdleOffMinutes > 0 && now - _lastActivity > _s.IdleOffMinutes * 60_000.0)
                SetMode(false, false, ModeReason.Idle);
        }
        _prev = pad.Buttons;
    }

    private void HandleCombo(PadSnapshot pad, double now)
    {
        bool all = (pad.Buttons & Combo) == Combo;
        if (all && !_comboDown)
        {
            _comboDown = true; _comboUsed = false; _comboStart = now;
            _wasLockedAtComboStart = _locked;
            if (!Active) { _held = true; ReleaseAll(); FireMode(true, ModeReason.ComboHold); }
        }
        else if (!all && _comboDown)
        {
            _comboDown = false;
            bool tap = !_comboUsed && now - _comboStart <= TapMaxMs && _s.TapToggles;
            if (tap)
            {
                // kısa basış: kilitli modu tersine çevir
                bool newLocked = !_wasLockedAtComboStart;
                bool wasActive = Active;
                _held = false; _locked = newLocked;
                if (!Active) ReleaseAll();
                if (wasActive != Active || newLocked) FireMode(Active, ModeReason.ComboTap);
            }
            else if (_held)
            {
                _held = false;
                if (!Active) { ReleaseAll(); FireMode(false, ModeReason.ComboRelease); }
            }
        }
    }

    private void HandleButtons(PadSnapshot pad, PadButton down, PadButton up, double now)
    {
        foreach (var b in ActionInfo.BindableButtons)
        {
            var action = _s.ActionFor(b);
            if (ActionInfo.FiresOnRelease(b))
            {
                // LB/RB birleşimin parçası: tek başına basılıp bırakılınca çalışır
                if ((up & b) != 0 && (_comboTainted & b) == 0 && !_comboDown && action != PadAction.None)
                {
                    if (ActionInfo.Holds(action)) { _out.MouseButton(ToMouse(action), true); _out.MouseButton(ToMouse(action), false); }
                    else _out.Perform(action);
                }
                continue;
            }
            if ((down & b) != 0)
            {
                if (action == PadAction.None) continue;
                if (_comboDown) _comboUsed = true;
                if (ActionInfo.Holds(action)) { _out.MouseButton(ToMouse(action), true); _holding[b] = action; }
                else
                {
                    _out.Perform(action);
                    if (ActionInfo.Repeats(action)) _nextRepeat[b] = now + RepeatDelayMs;
                }
            }
            else if ((up & b) != 0)
            {
                if (_holding.Remove(b, out var held)) _out.MouseButton(ToMouse(held), false);
                _nextRepeat.Remove(b);
            }
            else if (pad.Has(b) && _nextRepeat.TryGetValue(b, out var at) && now >= at)
            {
                if (ActionInfo.Repeats(action)) _out.Perform(action);
                _nextRepeat[b] = now + RepeatIntervalMs;
            }
        }
    }

    private void HandleSticks(PadSnapshot pad, double dt)
    {
        if (dt <= 0) return;
        Stick(_s.LeftStick, pad.LX, pad.LY, dt);
        Stick(_s.RightStick, pad.RX, pad.RY, dt);
    }

    private void Stick(StickRole role, short x, short y, double dt)
    {
        if (role == StickRole.None) return;
        var (vx, vy) = StickMath.Shape(x, y, _s.Deadzone, _s.PointerCurve);
        if (vx == 0 && vy == 0) { if (role == StickRole.Mouse) { _mx = _my = 0; } else { _sv = _sh = 0; } return; }
        if (_comboDown) _comboUsed = true;
        if (role == StickRole.Mouse)
        {
            _mx += vx * _s.PointerSpeed * dt;
            _my -= vy * _s.PointerSpeed * dt; // ekranda aşağı pozitif
            int dx = (int)Math.Truncate(_mx), dy = (int)Math.Truncate(_my);
            _mx -= dx; _my -= dy;
            _out.MoveMouse(dx, dy);
        }
        else
        {
            _sv += vy * _s.ScrollSpeed * dt;
            _sh += vx * _s.ScrollSpeed * dt;
            // Her karede birikeni gönder (120'den küçük "hassas" tekerlek adımları): tarayıcı/Stremio akıcı kaydırır.
            // Eskiden 15 birim beklenirdi; yavaş itişte olaylar seyrekleşip kaydırma kademeli görünüyordu.
            int v = (int)Math.Truncate(_sv);
            int h = (int)Math.Truncate(_sh);
            _sv -= v; _sh -= h;
            if (v != 0 || h != 0) _out.Scroll(v, h);
        }
    }

    /// <summary>Dışarıdan modu kapatır (oyun, bağlantı kopması, tepsi menüsü).</summary>
    public void ForceOff(ModeReason reason)
    {
        lock (_gate)
        {
            if (!Active) return;
            SetMode(false, false, reason);
        }
    }

    /// <summary>Tepsi menüsünden aç/kapa.</summary>
    public void SetLocked(bool on)
    {
        lock (_gate)
        {
            if (on == _locked) return;
            _lastActivity = double.NaN;
            SetMode(on, _held, ModeReason.Manual);
        }
    }

    private void SetMode(bool locked, bool held, ModeReason reason)
    {
        bool was = Active;
        _locked = locked; _held = held;
        if (!Active) ReleaseAll();
        if (was != Active) FireMode(Active, reason);
    }

    private void FireMode(bool active, ModeReason reason)
    {
        _mx = _my = _sv = _sh = 0;
        ModeChanged?.Invoke(active, reason);
    }

    private void ReleaseAll()
    {
        foreach (var (_, a) in _holding) _out.MouseButton(ToMouse(a), false);
        _holding.Clear();
        _nextRepeat.Clear();
    }

    private static MouseBtn ToMouse(PadAction a) => a switch
    {
        PadAction.RightClick => MouseBtn.Right,
        PadAction.MiddleClick => MouseBtn.Middle,
        _ => MouseBtn.Left,
    };
}

public static class StickMath
{
    /// <summary>Ölü bölge sonrası 0..1 büyüklük.</summary>
    public static double Magnitude(short x, short y, double deadzone)
    {
        double nx = x / 32767.0, ny = y / 32767.0;
        double m = Math.Min(1, Math.Sqrt(nx * nx + ny * ny));
        return m <= deadzone ? 0 : Math.Min(1, (m - deadzone) / (1 - deadzone));
    }

    /// <summary>Dairesel ölü bölge + ivme eğrisi; yön korunur.</summary>
    public static (double X, double Y) Shape(short x, short y, double deadzone, double curve)
    {
        double nx = x / 32767.0, ny = y / 32767.0;
        double m = Math.Sqrt(nx * nx + ny * ny);
        if (m <= deadzone || m == 0) return (0, 0);
        double n = Math.Min(1, (m - deadzone) / (1 - deadzone));
        double k = Math.Pow(n, curve) / m;
        return (nx * k, ny * k);
    }
}
