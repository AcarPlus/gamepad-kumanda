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
}
