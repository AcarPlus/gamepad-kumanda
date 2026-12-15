using System.IO;
using GamepadKumanda.Core;
using Xunit;

namespace GamepadKumanda.Tests;

public class AdminModeTests
{
    [Fact]
    public void YolKarsilastirmasiHarfVeSonEgikCizgiDuyarsiz()
    {
        Assert.True(AdminMode.SamePath(@"C:\Users\x\AppData\Local\Programs\Navi\Navi.exe", @"c:\users\X\appdata\local\programs\navi\NAVI.EXE"));
        Assert.False(AdminMode.SamePath(@"C:\Projects\navi\.test-surum\Navi.exe", @"C:\Users\x\AppData\Local\Programs\Navi\Navi.exe"));
        Assert.False(AdminMode.SamePath(null, @"C:\a.exe"));
    }

    [Fact]
    public void KopyaGuncelligiBoyutVeZamanla()
    {
        var dir = Directory.CreateTempSubdirectory("navi-test").FullName;
        try
        {
            string a = Path.Combine(dir, "a.exe"), b = Path.Combine(dir, "b.exe");
            File.WriteAllBytes(a, [1, 2, 3]);
            File.Copy(a, b);
            File.SetLastWriteTimeUtc(b, File.GetLastWriteTimeUtc(a));
            Assert.True(AdminMode.SameFile(a, b));
            File.SetLastWriteTimeUtc(b, File.GetLastWriteTimeUtc(a).AddMinutes(-5));
            Assert.False(AdminMode.SameFile(a, b)); // eski kopya: devretme
            Assert.False(AdminMode.SameFile(a, Path.Combine(dir, "yok.exe")));
        }
        finally { Directory.Delete(dir, true); }
    }
}
