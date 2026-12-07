using System.IO;
using GamepadKumanda.Core;
using GamepadKumanda.Native;

namespace GamepadKumanda.Tests;

public class EngineTests
{
    private sealed class FakeOut : IPadOutput
    {
        public List<string> Log { get; } = [];
        public int Dx, Dy, Scrolled;
        public void MoveMouse(int dx, int dy) { Dx += dx; Dy += dy; }
        public void Scroll(int v, int h) { Scrolled += v; }
        public void MouseButton(MouseBtn b, bool down) => Log.Add($"{b}:{(down ? "down" : "up")}");
        public void Perform(PadAction a) => Log.Add(a.ToString());
    }

    private static PadSnapshot P(PadButton b = PadButton.None, short rx = 0, short ry = 0, short lx = 0, short ly = 0)
        => new(b, 0, 0, lx, ly, rx, ry);

    private static (Engine e, FakeOut o, List<(bool, ModeReason)> modes) Make(AppSettings? s = null)
    {
        var o = new FakeOut();
        var e = new Engine(s ?? new AppSettings(), o);
        var modes = new List<(bool, ModeReason)>();
        e.ModeChanged += (a, r) => modes.Add((a, r));
        return (e, o, modes);
    }

    private static double Tap(Engine e, double t, double holdMs = 120)
    {
        e.Tick(P(Engine.Combo), t);
        e.Tick(P(Engine.Combo), t + holdMs);
        e.Tick(P(), t + holdMs + 8);
        return t + holdMs + 16;
    }

    [Fact]
    public void Inactive_by_default_and_ignores_buttons_and_sticks()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        e.Tick(P(PadButton.DpadUp | PadButton.A, rx: 32000), 10);
        e.Tick(P(PadButton.DpadUp | PadButton.A, rx: 32000), 30);
        Assert.False(e.Active);
        Assert.Empty(o.Log);
        Assert.Equal(0, o.Dx);
    }

    [Fact]
    public void Combo_tap_locks_and_second_tap_unlocks()
    {
        var (e, _, modes) = Make();
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        Assert.True(e.Active);
        Assert.True(e.Locked);
        t = Tap(e, t + 100);
        Assert.False(e.Active);
        Assert.Equal((false, ModeReason.ComboTap), modes[^1]);
    }

    [Fact]
    public void Partial_combo_does_nothing()
    {
        var (e, _, _) = Make();
        e.Tick(P(), 0);
        e.Tick(P(PadButton.LB | PadButton.RB | PadButton.LeftThumb), 10);
        e.Tick(P(), 50);
        Assert.False(e.Active);
    }

    [Fact]
    public void Holding_combo_is_temporary_and_using_it_does_not_lock()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        e.Tick(P(Engine.Combo), 10);
        Assert.True(e.Active);
        e.Tick(P(Engine.Combo | PadButton.DpadUp), 30);
        e.Tick(P(Engine.Combo), 60);
        e.Tick(P(), 90); // kısa da olsa kullanıldı → kilitlenmez
        Assert.False(e.Active);
        Assert.Contains("VolumeUp", o.Log);
    }

    [Fact]
    public void Long_hold_without_use_does_not_lock()
    {
        var (e, _, _) = Make();
        e.Tick(P(), 0);
        e.Tick(P(Engine.Combo), 10);
        e.Tick(P(Engine.Combo), 900);
        e.Tick(P(), 910);
        Assert.False(e.Active);
    }

    [Fact]
    public void Default_bindings_match_requested_design()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        foreach (var b in new[] { PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft })
        {
            e.Tick(P(b), t); e.Tick(P(), t + 20); t += 40;
        }
        Assert.Equal(["VolumeUp", "VolumeDown", "PrevTrack"], o.Log);
        o.Log.Clear();
        e.Tick(P(PadButton.A), t); e.Tick(P(), t + 20);
        e.Tick(P(PadButton.B), t + 40); e.Tick(P(), t + 60);
        Assert.Equal(["Left:down", "Left:up", "Right:down", "Right:up"], o.Log);
        o.Log.Clear();
        e.Tick(P(PadButton.Back), t + 80); e.Tick(P(), t + 100);
        e.Tick(P(PadButton.Start), t + 120); e.Tick(P(), t + 140);
        Assert.Equal(["CloseWindow", "DisplayToggle"], o.Log);
    }

    [Fact]
    public void Volume_repeats_while_held()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        for (double x = t; x < t + 1000; x += 8) e.Tick(P(PadButton.DpadUp), x);
        int n = o.Log.Count(l => l == "VolumeUp");
        Assert.InRange(n, 8, 12); // 1 + (1000-380)/70 ≈ 9-10
    }

    [Fact]
    public void Right_stick_moves_mouse_right_and_up()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        for (double x = t; x <= t + 1000; x += 8) e.Tick(P(rx: 32767, ry: 32767 / 2), x);
        Assert.True(o.Dx > 500, $"dx={o.Dx}");
        Assert.True(o.Dy < 0, $"dy={o.Dy}");
    }

    [Fact]
    public void Small_drift_is_ignored()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        for (double x = t; x <= t + 1000; x += 8) e.Tick(P(rx: -64, ry: 1071), x);
        Assert.Equal(0, o.Dx); Assert.Equal(0, o.Dy);
    }

    [Fact]
    public void Left_stick_scrolls()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        for (double x = t; x <= t + 500; x += 8) e.Tick(P(ly: -32767), x);
        Assert.True(o.Scrolled < -200, $"scroll={o.Scrolled}");
    }

    [Fact]
    public void Turning_off_releases_held_click()
    {
        var (e, o, _) = Make();
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        e.Tick(P(PadButton.A), t);
        e.ForceOff(ModeReason.FullscreenGame);
        Assert.Equal(["Left:down", "Left:up"], o.Log);
        Assert.False(e.Active);
    }

    [Fact]
    public void Idle_turns_locked_mode_off()
    {
        var (e, _, modes) = Make(new AppSettings { IdleOffMinutes = 1 });
        e.Tick(P(), 0);
        double t = Tap(e, 10);
        e.Tick(P(), t + 30_000);
        Assert.True(e.Active);
        e.Tick(P(), t + 61_000);
        Assert.False(e.Active);
        Assert.Equal(ModeReason.Idle, modes[^1].Item2);
    }

    [Fact]
    public void Button_held_before_mode_does_not_fire()
    {
        var (e, o, _) = Make();
        e.Tick(P(PadButton.A), 0);
        e.Tick(P(PadButton.A | Engine.Combo), 10);
        e.Tick(P(PadButton.A | Engine.Combo), 50);
        Assert.Empty(o.Log);
    }
}

public class StickMathTests
{
    [Fact]
    public void Deadzone_and_full_push()
    {
        Assert.Equal(0, StickMath.Magnitude(3000, 0, 0.16));
        Assert.Equal(1, StickMath.Magnitude(32767, 0, 0.16), 3);
        var (x, y) = StickMath.Shape(0, 32767, 0.16, 2);
        Assert.Equal(0, x, 5); Assert.Equal(1, y, 3);
    }

    [Fact]
    public void Curve_makes_small_push_slow()
    {
        var (lin, _) = StickMath.Shape(16000, 0, 0.1, 1);
        var (cur, _) = StickMath.Shape(16000, 0, 0.1, 2);
        Assert.True(cur < lin);
    }
}

public class SettingsTests
{
    [Fact]
    public void Round_trip_and_normalize()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gk-{Guid.NewGuid():N}.json");
        try
        {
            var s = new AppSettings { PointerSpeed = 99999 };
            s.Bindings[PadButton.X] = PadAction.TouchKeyboard;
            s.Save(path);
            var l = AppSettings.Load(path);
            Assert.Equal(5000, l.PointerSpeed);
            Assert.Equal(PadAction.TouchKeyboard, l.ActionFor(PadButton.X));
            Assert.Equal(PadAction.VolumeUp, l.ActionFor(PadButton.DpadUp));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Old_settings_get_new_shortcuts_only_on_empty_buttons()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gk-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{"Bindings":{"Start":"None","Back":"TaskView"}}""");
        try
        {
            var l = AppSettings.Load(path);
            Assert.Equal(PadAction.DisplayToggle, l.ActionFor(PadButton.Start));
            Assert.Equal(PadAction.TaskView, l.ActionFor(PadButton.Back));
            Assert.Equal(AppSettings.CurrentVersion, l.SettingsVersion);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Unknown_action_names_become_none_and_keep_other_settings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gk-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{"PointerSpeed":1800,"SettingsVersion":3,"Bindings":{"X":"OlmayanEylem","Y":"ShowDesktop"}}""");
        try
        {
            var l = AppSettings.Load(path);
            Assert.Equal(PadAction.None, l.ActionFor(PadButton.X));
            Assert.Equal(PadAction.ShowDesktop, l.ActionFor(PadButton.Y));
            Assert.Equal(1800, l.PointerSpeed);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Pad_layout_defaults_to_xbox_and_names_follow_it()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gk-{Guid.NewGuid():N}.json");
        try
        {
            Assert.Equal(PadLayout.Xbox, new AppSettings().PadLayout);
            new AppSettings { PadLayout = PadLayout.DualSense }.Save(path);
            Assert.Equal(PadLayout.DualSense, AppSettings.Load(path).PadLayout);
            Assert.Equal("LB", ActionInfo.ButtonName(PadButton.LB, PadLayout.Xbox));
            Assert.Equal("Çarpı", ActionInfo.ButtonName(PadButton.A, PadLayout.DualSense));
            Assert.Equal(("L2", "R2"), ActionInfo.TriggerNames(PadLayout.DualSense));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Corrupt_file_gives_defaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gk-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{bozuk");
        try { Assert.Equal(StickRole.Mouse, AppSettings.Load(path).RightStick); }
        finally { File.Delete(path); }
    }
}

public class SystemTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void Hdr_state_is_read_without_changing_anything()
    {
        var state = GamepadKumanda.Native.Hdr.State(); // yalnız okur
        output.WriteLine("HDR durumu: " + (state?.ToString() ?? "HDR'lı ekran yok"));
        Assert.Equal("HDR aç / kapat", ActionInfo.Name(PadAction.HdrToggle));
    }

    [Fact]
    public void Volume_is_read_from_core_audio()
    {
        var v = SystemVolume.Read();
        output.WriteLine("Ses: " + (v?.ToString() ?? "okunamadı"));
        if (v is { } x) Assert.InRange(x.Level, 0f, 1f);
    }
}
