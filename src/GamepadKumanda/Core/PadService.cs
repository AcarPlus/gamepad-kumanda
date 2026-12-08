using System.Diagnostics;
using GamepadKumanda.Native;

namespace GamepadKumanda.Core;

/// <summary>Arka planda gamepad'i okur (≈125 Hz) ve motoru çalıştırır.</summary>
public sealed class PadService : IDisposable
{
    private readonly Engine _engine;
    private readonly Func<AppSettings> _settings;
    private readonly Thread _thread;
    private volatile bool _stop;
    private int _slot = -1;

    public PadSnapshot Latest { get; private set; }
    /// <summary>Oyunların gördüğü sanal kumanda (yalnız bu iş parçacığı kullanır).</summary>
    public VirtualPad Virtual { get; } = new();
    /// <summary>Gerçek kumanda HidHide ile gizlendi mi (gizlenmeden sanal kumanda takılmaz; yoksa oyun iki kumanda görür).</summary>
    public volatile bool Hidden;
    public bool Connected { get; private set; }
    public event Action<bool>? ConnectionChanged;

    public PadService(Engine engine, Func<AppSettings> settings)
    {
        _engine = engine;
        _settings = settings;
        Virtual.Rumble += (large, small) => { int slot = _slot; if (slot >= 0) try { XInputVibration.Set(slot, large, small); } catch { } };
        _thread = new Thread(Loop) { IsBackground = true, Name = "Gamepad", Priority = ThreadPriority.AboveNormal };
    }

    public void Start() => _thread.Start();

    private void Loop()
    {
        using var sleeper = new Win32.PreciseSleeper();
        var sw = Stopwatch.StartNew();
        double nextScan = 0;
        try
        {
            while (!_stop)
            {
                double now = sw.Elapsed.TotalMilliseconds;
                bool hide = _settings().HideFromGames && Hidden;
                if (!hide && Virtual.Plugged) Virtual.Unplug();
                if (_slot < 0)
                {
                    if (now >= nextScan) { FindSlot(); nextScan = now + 1000; }
                    if (_slot < 0) { sleeper.Sleep(50); continue; }
                }

                if (XInput.GetState(_slot, out var st) != XInput.ErrorSuccess)
                {
                    _slot = -1;
                    Virtual.Unplug();
                    SetConnected(false);
                    _engine.ForceOff(ModeReason.Disconnected);
                    continue;
                }
                var g = st.Gamepad;
                var snap = new PadSnapshot((PadButton)g.Buttons, g.LeftTrigger, g.RightTrigger, g.ThumbLX, g.ThumbLY, g.ThumbRX, g.ThumbRY);
                Latest = snap;
                try { _engine.Tick(snap, now); } catch (Exception ex) { Log.Write("Tick: " + ex.Message); }

                // Gerçek kumanda gizliyken oyun sanal kumandayı görür: komut modu kapalıyken girdi aynen gider, açıkken hiçbir şey gitmez
                if (hide && !Virtual.Plugged) Virtual.Plug(now);
                if (Virtual.Plugged) Virtual.Submit(PadForward.For(snap, _engine.Active));

                sleeper.Sleep(_engine.Active ? 8 : Virtual.Plugged ? 2 : 16);
            }
        }
        finally { Virtual.Dispose(); }
    }

    private void FindSlot()
    {
        for (int i = 0; i < 4; i++)
        {
            if (i == Virtual.Slot) continue;   // kendi sanal kumandamızı okumayalım
            if (XInput.GetState(i, out _) == XInput.ErrorSuccess) { _slot = i; SetConnected(true); return; }
        }
    }

    private void SetConnected(bool c)
    {
        if (Connected == c) return;
        Connected = c;
        Log.Write(c ? $"Kumanda bağlandı (XInput yuvası {_slot})" : "Kumanda bağlantısı koptu");
        ConnectionChanged?.Invoke(c);
    }

    public void Dispose() { _stop = true; if (!_thread.Join(1000)) Virtual.Dispose(); }
}

public static class Log
{
    private static readonly object Gate = new();
    public static string PathName => System.IO.Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "gunluk.txt");
    public static void Write(string line)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
                var fi = new FileInfo(PathName);
                if (fi.Exists && fi.Length > 512_000) fi.Delete();
                File.AppendAllText(PathName, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
