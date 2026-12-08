using GamepadKumanda.Core;
using GamepadKumanda.Native;
using Xunit;

namespace GamepadKumanda.Tests;

/// <summary>R1/RB (ve L1/LB) birleşimin parçası olsa da atanabilir: tek başına basılıp bırakılınca çalışır.</summary>
public class ShoulderTests
{
    private sealed class Out : IPadOutput
    {
        public List<PadAction> Done { get; } = [];
        public void MoveMouse(int dx, int dy) { }
        public void Scroll(int v, int h) { }
        public void MouseButton(MouseBtn b, bool down) { }
        public void Perform(PadAction a) => Done.Add(a);
    }

    private static PadSnapshot P(PadButton b = PadButton.None) => new(b, 0, 0, 0, 0, 0, 0);

    private static (Engine e, Out o) Locked()
    {
        var o = new Out();
        var e = new Engine(new AppSettings(), o);
        e.Tick(P(), 0);
        e.Tick(P(Engine.Combo), 10);
        e.Tick(P(Engine.Combo), 100);
        e.Tick(P(), 110);
        Assert.True(e.Locked);
        return (e, o);
    }

    [Fact]
    public void R1VarsayilanEkranKlavyesi() => Assert.Equal(PadAction.TouchKeyboard, new AppSettings().ActionFor(PadButton.RB));

    [Fact]
    public void R1TekBasinaBirakilincaCalisir()
    {
        var (e, o) = Locked();
        e.Tick(P(PadButton.RB), 200);
        Assert.Empty(o.Done);   // basarken değil
        e.Tick(P(), 260);
        Assert.Equal([PadAction.TouchKeyboard], o.Done);
    }

    [Fact]
    public void BirlesimleKapatirkenR1Calismaz()
    {
        var (e, o) = Locked();
        e.Tick(P(PadButton.RB), 200);
        e.Tick(P(Engine.Combo), 220);
        e.Tick(P(Engine.Combo), 300);
        e.Tick(P(), 310);
        Assert.False(e.Active);
        Assert.Empty(o.Done);
    }

    [Fact]
    public void BirlesimleAcarkenR1Calismaz()
    {
        var (_, o) = Locked();
        Assert.Empty(o.Done);
    }

    [Fact]
    public void EskiAyarlaraR1EklenirAmaKullaniciAtamasiKorunur()
    {
        var s = new AppSettings { SettingsVersion = 10 };
        s.Bindings.Remove(PadButton.RB);
        s.Normalize();
        Assert.Equal(PadAction.TouchKeyboard, s.ActionFor(PadButton.RB));

        var t = new AppSettings { SettingsVersion = 10 };
        t.Bindings[PadButton.RB] = PadAction.Mute;
        t.Normalize();
        Assert.Equal(PadAction.Mute, t.ActionFor(PadButton.RB));
    }
}
