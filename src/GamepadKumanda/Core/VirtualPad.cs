using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace GamepadKumanda.Core;

/// <summary>
/// Oyunların gördüğü sanal Xbox 360 kumandası (ViGEmBus). Komut modu kapalıyken gerçek kumandanın girdisi buraya aktarılır,
/// açıkken nötr gönderilir; gerçek kumanda HidHide ile diğer programlardan gizlenir. Yalnız kumanda iş parçacığından çağrılır.
/// </summary>
public sealed class VirtualPad : IDisposable
{
    private ViGEmClient? _client;
    private IXbox360Controller? _pad;
    private PadSnapshot _last;
    private bool _sentAny;
    private double _retryAt;

    /// <summary>Oyun titreşim isteyince (büyük, küçük motor).</summary>
    public event Action<byte, byte>? Rumble;

    public bool Plugged => _pad != null;
    /// <summary>Sanal kumandanın XInput yuvası (bilinmiyorsa -1).</summary>
    public int Slot { get; private set; } = -1;
    public static string Status { get; private set; } = "";

    /// <summary>Sanal kumandayı takar; ViGEmBus yoksa false (birkaç saniyede bir yeniden dener).</summary>
    public bool Plug(double now)
    {
        if (_pad != null) return true;
        if (now < _retryAt) return false;
        if (_halfPlugged)
        {
            // Yarım kalan takmanın bağlantısı şimdi kapatılır: hedef bus'a düştüyse bus onu bu bağlantıyla birlikte kaldırır
            _halfPlugged = false;
            _client?.Dispose(); _client = null;
            Log.Write($"Sanal kumanda: yarım kalan takmanın bağlantısı kapatıldı (bus'ta {VirtualPadsOnBus()} sanal kumanda)");
        }
        IXbox360Controller? pad = null;
        try
        {
            _client ??= new ViGEmClient();
            pad = _client.CreateXbox360Controller();
            pad.FeedbackReceived += (_, e) => Rumble?.Invoke(e.LargeMotor, e.SmallMotor);
            pad.AutoSubmitReport = false;
            pad.Connect();
            _pad = pad;
            _sentAny = false;
            var connected = pad;
            var idx = Task.Run(() => { try { return connected.UserIndex; } catch { return -1; } });
            Slot = idx.Wait(1500) ? idx.Result : -1;
            Status = "Sanal kumanda bağlı";
            Log.Write($"Sanal kumanda takıldı (XInput yuvası {Slot}, bus'ta {VirtualPadsOnBus()} sanal kumanda)");
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception && _client != null)
        {
            // ViGEmBus var ama takma bitmedi (açılışta sistem meşgulken "İşlem başarıyla tamamlandı" hatası). Hedef birkaç saniye
            // sonra yine de bus'a düşüyor; bağlantı hemen kapatılırsa bus onu kaldıramıyor ve yeniden başlatmaya dek sahipsiz
            // "hayalet" kumanda kalıyor (oyunlar fazladan kumanda görür, yuvalar kayar). Bağlantı bir sonraki denemeye dek açık kalır.
            try { (pad as IDisposable)?.Dispose(); } catch { }
            _halfPlugged = true;
            Status = "Sanal kumanda yeniden deneniyor";
            _retryAt = now + 5_000;
            Log.Write("Sanal kumanda takılamadı, 5 sn sonra yeniden denenecek: " + ex.Message);
            return false;
        }
        catch (Exception ex)
        {
            try { (pad as IDisposable)?.Dispose(); } catch { }
            Status = "ViGEmBus sürücüsü bulunamadı";
            _client?.Dispose(); _client = null;
            _retryAt = now + 10_000;
            Log.Write("Sanal kumanda takılamadı: " + ex.Message);
            return false;
        }
    }

    private bool _halfPlugged;

    /// <summary>ViGEmBus'taki sanal Xbox 360 kumandası sayısı (günlük için; hayalet kaldı mı görülsün).</summary>
    internal static int VirtualPadsOnBus()
    {
        try { return CountVirtualPads(Native.DeviceTree.PresentIds(), Native.DeviceTree.Parent); }
        catch { return -1; }
    }

    /// <summary>Üst aygıtı ROOT\ olan (ViGEmBus) USB\VID_045E&amp;PID_028E\&lt;seri&gt; aygıtları.</summary>
    internal static int CountVirtualPads(IEnumerable<string> presentIds, Func<string, string?> parentOf) =>
        presentIds.Count(id => id.StartsWith(@"USB\VID_045E&PID_028E\", StringComparison.OrdinalIgnoreCase)
                               && parentOf(id) is { } p && p.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase));

    public void Unplug()
    {
        if (_pad == null) return;
        try { _pad.Disconnect(); } catch { }
        _pad = null; Slot = -1;
        Log.Write("Sanal kumanda çıkarıldı");
    }

    /// <summary>Durumu oyuna gönderir (aynıysa göndermez).</summary>
    public void Submit(PadSnapshot s)
    {
        if (_pad == null || (_sentAny && s == _last)) return;
        _last = s; _sentAny = true;
        var b = s.Buttons;
        _pad.ResetReport();
        _pad.SetButtonState(Xbox360Button.Up, (b & PadButton.DpadUp) != 0);
        _pad.SetButtonState(Xbox360Button.Down, (b & PadButton.DpadDown) != 0);
        _pad.SetButtonState(Xbox360Button.Left, (b & PadButton.DpadLeft) != 0);
        _pad.SetButtonState(Xbox360Button.Right, (b & PadButton.DpadRight) != 0);
        _pad.SetButtonState(Xbox360Button.Start, (b & PadButton.Start) != 0);
        _pad.SetButtonState(Xbox360Button.Back, (b & PadButton.Back) != 0);
        _pad.SetButtonState(Xbox360Button.LeftThumb, (b & PadButton.LeftThumb) != 0);
        _pad.SetButtonState(Xbox360Button.RightThumb, (b & PadButton.RightThumb) != 0);
        _pad.SetButtonState(Xbox360Button.LeftShoulder, (b & PadButton.LB) != 0);
        _pad.SetButtonState(Xbox360Button.RightShoulder, (b & PadButton.RB) != 0);
        _pad.SetButtonState(Xbox360Button.A, (b & PadButton.A) != 0);
        _pad.SetButtonState(Xbox360Button.B, (b & PadButton.B) != 0);
        _pad.SetButtonState(Xbox360Button.X, (b & PadButton.X) != 0);
        _pad.SetButtonState(Xbox360Button.Y, (b & PadButton.Y) != 0);
        _pad.SetSliderValue(Xbox360Slider.LeftTrigger, s.LT);
        _pad.SetSliderValue(Xbox360Slider.RightTrigger, s.RT);
        _pad.SetAxisValue(Xbox360Axis.LeftThumbX, s.LX);
        _pad.SetAxisValue(Xbox360Axis.LeftThumbY, s.LY);
        _pad.SetAxisValue(Xbox360Axis.RightThumbX, s.RX);
        _pad.SetAxisValue(Xbox360Axis.RightThumbY, s.RY);
        try { _pad.SubmitReport(); } catch (Exception ex) { Log.Write("Sanal kumanda: " + ex.Message); Unplug(); }
    }

    public void Dispose() { Unplug(); _client?.Dispose(); _client = null; }
}

/// <summary>Komut modu açıkken oyuna giden durum: hiçbir tuş/çubuk yok.</summary>
public static class PadForward
{
    public static PadSnapshot For(PadSnapshot real, bool commandMode) => commandMode ? default : real;
}
