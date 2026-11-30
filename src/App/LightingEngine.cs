using System.Diagnostics;
using System.Drawing;

namespace LightweightRgb;

/// <summary>
/// Background thread that owns the keyboard: connects/reconnects, renders the current effect,
/// and only streams frames while something is animating (otherwise just a periodic keepalive).
/// </summary>
public sealed class LightingEngine : IDisposable
{
    private const int FrameMs = 33;              // ~30 fps while animating
    private const int KeepaliveMs = 20_000;      // re-send static frames so the keyboard never times out
    private const int ReconnectMs = 2_000;

    private readonly object _lock = new();
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(false);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<KeyPress> _presses = new();
    private AppSettings _settings;
    private RenderParams _params;
    private int _version, _sentVersion = -1;
    private volatile bool _running = true, _paused;
    private K65Device? _device;
    private System.Threading.Timer? _saveTimer;

    public Color[] Preview { get; } = new Color[KeyLayout.Keys.Count];   // pre-brightness colours, for the editor
    public string Status { get; private set; } = "Starting…";
    public bool Connected => _device != null;
    public event Action? StatusChanged;
    public event Action? SettingsChanged;

    public LightingEngine(AppSettings settings)
    {
        _settings = settings;
        _params = RenderParams.From(settings);
        _thread = new Thread(Run) { IsBackground = true, Name = "Lighting", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    private int _hwBrightness = -1;

    /// <summary>Cheap reads for hot paths (no settings clone).</summary>
    public int Brightness => _settings.Brightness;
    public EffectKind Effect => _settings.Effect;

    /// <summary>Snapshot copy of the current settings.</summary>
    public AppSettings Settings { get { lock (_lock) return _settings.Clone(); } }

    public void Update(Action<AppSettings> change)
    {
        lock (_lock)
        {
            change(_settings);
            _settings.Speed = Math.Clamp(_settings.Speed, 1, 10);
            _settings.Brightness = Math.Clamp(_settings.Brightness, 0, 100);
            _params = RenderParams.From(_settings);
            _version++;
        }
        _wake.Set();
        SettingsChanged?.Invoke();
        // Debounced save so dragging a slider doesn't hammer the disk.
        _saveTimer?.Dispose();
        _saveTimer = new System.Threading.Timer(_ => SaveNow(), null, 600, Timeout.Infinite);
    }

    public void SaveNow()
    {
        try { lock (_lock) _settings.Save(); } catch { }
    }

    public void KeyPressed(int keyIndex)
    {
        if (keyIndex < 0) return;
        lock (_lock)
        {
            if (!Effects.UsesKeypresses(_params.Effect)) return;
            _presses.Add(new KeyPress(keyIndex, _clock.Elapsed.TotalSeconds));
            if (_presses.Count > 64) _presses.RemoveAt(0);
        }
        _wake.Set();
    }

    /// <summary>Release the keyboard (e.g. system sleep). It falls back to its onboard lighting.</summary>
    public void Pause() { _paused = true; _wake.Set(); }
    public void Resume() { _paused = false; _sentVersion = -1; _wake.Set(); }

    /// <summary>Small rolling log (status changes and errors only) for troubleshooting.</summary>
    public static void Log(string msg)
    {
        try
        {
            var path = Path.Combine(AppSettings.Dir, "log.txt");
            Directory.CreateDirectory(AppSettings.Dir);
            if (File.Exists(path) && new FileInfo(path).Length > 256 * 1024) File.Delete(path);
            File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {msg}{Environment.NewLine}");
        }
        catch { }
    }

    private void SetStatus(string s)
    {
        if (s == Status) return;
        Log(s);
        Status = s;
        StatusChanged?.Invoke();
    }

    private void Run()
    {
        var keyColors = new Color[KeyLayout.Keys.Count];
        var slots = new Color[K65Device.SlotCount];
        long lastSend = 0, lastConnectTry = -ReconnectMs, lastBrightnessPoll = 0;

        while (_running)
        {
            if (_paused)
            {
                Disconnect("Paused (keyboard using its own lighting)");
                _wake.WaitOne(1000);
                continue;
            }

            if (_device == null)
            {
                long now = _clock.ElapsedMilliseconds;
                if (now - lastConnectTry >= ReconnectMs)
                {
                    lastConnectTry = now;
                    try { _device = K65Device.TryOpen(); } catch { _device = null; }
                    if (_device != null) { _sentVersion = -1; _hwBrightness = -1; SetStatus($"Connected: {_device.Name}"); }
                    else { SetStatus("Keyboard not found. Retrying…"); Log("  open failed: " + K65Device.LastError); }
                }
                if (_device == null) { _wake.WaitOne(ReconnectMs); continue; }
            }

            RenderParams p; int version, brightness; bool pressesActive;
            double t = _clock.Elapsed.TotalSeconds;
            lock (_lock)
            {
                p = _params; version = _version; brightness = _settings.Brightness;
                double life = Effects.PressLifetime(p);
                _presses.RemoveAll(x => t - x.Time > life);
                pressesActive = _presses.Count > 0 && Effects.UsesKeypresses(p.Effect);
                Effects.Render(p, t, _presses, keyColors);
            }
            lock (Preview) Array.Copy(keyColors, Preview, keyColors.Length);

            bool animating = Effects.IsAnimated(p.Effect) || pressesActive;
            long nowMs = _clock.ElapsedMilliseconds;
            bool due = animating || version != _sentVersion || nowMs - lastSend >= KeepaliveMs;

            try
            {
                // Brightness is the keyboard's own hardware dimmer (0..1000), so colours keep full resolution.
                if (brightness * 10 != _hwBrightness)
                {
                    _device.SetHardwareBrightness(brightness * 10);
                    _hwBrightness = brightness * 10;
                }
                else if (nowMs - lastBrightnessPoll >= KeepaliveMs)
                {
                    // Pick up changes made with the keyboard's own Fn brightness keys.
                    lastBrightnessPoll = nowMs;
                    int hw = _device.GetHardwareBrightness();
                    if (hw != _hwBrightness)
                    {
                        _hwBrightness = (int)Math.Round(hw / 10.0) * 10;
                        Update(s => s.Brightness = _hwBrightness / 10);
                    }
                }
            }
            catch (Exception ex)
            {
                Disconnect($"Connection lost: {ex.Message}");
                continue;
            }

            if (due)
            {
                Array.Clear(slots);
                for (int i = 0; i < keyColors.Length; i++)
                    slots[KeyLayout.Keys[i].Slot] = keyColors[i];
                try
                {
                    _device.SendFrame(slots);
                    _sentVersion = version;
                    lastSend = nowMs;
                }
                catch (Exception ex)
                {
                    Disconnect($"Connection lost: {ex.Message}");
                    continue;
                }
            }

            int wait = animating ? Math.Max(1, FrameMs - (int)(_clock.ElapsedMilliseconds - nowMs)) : 1000;
            _wake.WaitOne(wait);
        }
        Disconnect("Stopped");
    }

    private void Disconnect(string status)
    {
        if (_device != null)
        {
            try { _device.Dispose(); } catch { }
            _device = null;
        }
        SetStatus(status);
    }

    public void Dispose()
    {
        _running = false;
        _wake.Set();
        _thread.Join(2000);
        _saveTimer?.Dispose();
        SaveNow();
    }
}
