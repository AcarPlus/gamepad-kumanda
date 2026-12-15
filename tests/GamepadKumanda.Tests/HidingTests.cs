using GamepadKumanda.Core;
using Xunit;

namespace GamepadKumanda.Tests;

public class HidingTests
{
    // Gerçek kumanda: HID IG_01 → USB MI_00 (XInput) → USB aygıtı → kök hub → PCI.  Sanal: HID IG_00 → USB 045E → ROOT\SYSTEM
    private static readonly Dictionary<string, string> Parents = new()
    {
        [@"HID\VID_0283&PID_0001&IG_01\A&7"] = @"USB\VID_0283&PID_0001&MI_00\A&5",
        [@"USB\VID_0283&PID_0001&MI_00\A&5"] = @"USB\VID_0283&PID_0001\00006F",
        [@"USB\VID_0283&PID_0001\00006F"] = @"USB\ROOT_HUB30\4&1",
        [@"USB\ROOT_HUB30\4&1"] = @"PCI\VEN_1022&DEV_15B6\4&2",
        [@"HID\VID_045E&PID_028E&IG_00\3&8"] = @"USB\VID_045E&PID_028E\01",
        [@"USB\VID_045E&PID_028E\01"] = @"ROOT\SYSTEM\0002",
        [@"HID\VID_0283&PID_0001&MI_01&COL01\B&3"] = @"USB\VID_0283&PID_0001&MI_01\A&6",
    };
    private static string? Parent(string id) => Parents.GetValueOrDefault(id);

    [Fact]
    public void SanalKumandaVeKlavyeArabirimiGizlenmez()
    {
        var ids = GameHider.PhysicalDevices(Parents.Keys, Parent);
        Assert.Equal([@"USB\VID_0283&PID_0001&MI_00\A&5", @"HID\VID_0283&PID_0001&IG_01\A&7"], ids);
    }

    [Fact]
    public void UstAygitiBulunamayanAtlanir() => Assert.Empty(GameHider.PhysicalDevices(Parents.Keys, _ => null));

    [Fact]
    public void KomutModundaOyunaHicbirSeyGitmez()
    {
        var s = new PadSnapshot(PadButton.A | PadButton.LB, 200, 10, 1000, -2000, 30000, 5);
        Assert.Equal(default, PadForward.For(s, commandMode: true));
        Assert.Equal(s, PadForward.For(s, commandMode: false));
    }

    [Fact]
    public void GizlemeVarsayilanAcik() => Assert.True(new AppSettings().HideFromGames);

    [Fact]
    public void HayaletSanalKumandaVarkenGercekKumandaOkunur()
    {
        // Yuva 0: sızmış hayalet (045E:028E), yuva 1: gerçek 0283 kumanda, kendi sanal kumandamızın yuvası bilinmiyor
        Assert.Equal(1, PadService.PickSlot(i => i <= 1, i => i == 0, ownVirtualSlot: -1));
        // Kendi sanal kumandamız yuva 0'da: atlanır
        Assert.Equal(1, PadService.PickSlot(i => i <= 1, _ => false, ownVirtualSlot: 0));
    }

    [Fact]
    public void YalnizXbox360VarsaOSecilir()
    {
        Assert.Equal(2, PadService.PickSlot(i => i == 2, _ => true, ownVirtualSlot: -1));
        Assert.Equal(-1, PadService.PickSlot(_ => false, _ => false, ownVirtualSlot: -1));
    }

    [Fact]
    public void BustakiSanalKumandalarSayilir()
    {
        var ids = new[] { @"USB\VID_045E&PID_028E\01", @"USB\VID_045E&PID_028E\02", @"USB\VID_045E&PID_028E&IG_00\2&1", @"USB\VID_0283&PID_0001&MI_00\A&5" };
        string? parent(string id) => id.EndsWith(@"\02") ? @"USB\ROOT_HUB30\4&1" : @"ROOT\SYSTEM\0002";
        // \02 gerçek bir Xbox 360 kolu (üstü USB hub), IG_00 çocuk aygıt: sayılmaz
        Assert.Equal(1, VirtualPad.CountVirtualPads(ids, parent));
    }

    [Fact]
    public void YenidenBaslatilanAygitXInputArabirimi()
    {
        Assert.True(GameHider.IsXInputInterface(@"USB\VID_0283&PID_0001&MI_00\A&215A866B&0&0000"));
        Assert.False(GameHider.IsXInputInterface(@"HID\VID_0283&PID_0001&IG_00\C&44BC786&0&0000"));
        Assert.False(GameHider.IsXInputInterface(@"USB\VID_0283&PID_0001&IG_00\B&13DC1562&0&00"));
    }
}
