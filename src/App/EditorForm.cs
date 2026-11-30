using System.Drawing;
using System.Drawing.Drawing2D;

namespace LightweightRgb;

public sealed class EditorForm : Form
{
    private static readonly Color Bg = Color.FromArgb(24, 24, 28), PanelBg = Color.FromArgb(34, 34, 40),
        Fg = Color.FromArgb(230, 230, 235), Dim = Color.FromArgb(150, 150, 160);

    private static readonly Color[] Palette =
    {
        Color.FromArgb(255, 0, 0), Color.FromArgb(255, 90, 0), Color.FromArgb(255, 200, 0), Color.FromArgb(0, 255, 60),
        Color.FromArgb(0, 255, 200), Color.FromArgb(0, 162, 255), Color.FromArgb(0, 0, 255), Color.FromArgb(150, 0, 255),
        Color.FromArgb(255, 0, 200), Color.White, Color.Black,
    };

    private readonly LightingEngine _engine;
    private readonly KeyboardCanvas _canvas;
    private readonly ComboBox _effect = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 210 };
    private readonly Button _c1 = SwatchButton(), _c2 = SwatchButton();
    private readonly TrackBar _speed = new() { Minimum = 1, Maximum = 10, TickStyle = TickStyle.None, Width = 200, AutoSize = false, Height = 30 };
    private readonly TrackBar _bright = new() { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, Width = 200, AutoSize = false, Height = 30, LargeChange = 10 };
    private readonly Label _speedVal = new() { AutoSize = true, ForeColor = Dim }, _brightVal = new() { AutoSize = true, ForeColor = Dim };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Dim }, _hint = new() { AutoSize = true, ForeColor = Dim };
    private readonly CheckBox _paintKeys = new() { Text = "Paint by pressing keys", AutoSize = true, ForeColor = Fg };
    private readonly CheckBox _autostart = new() { Text = "Start with Windows", AutoSize = true, ForeColor = Fg };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 33 };
    private bool _syncing;

    public EditorForm(TrayApp app)
    {
        _engine = app.Engine;
        Text = "Lightweight RGB";
        Icon = AppIcon.Create();
        BackColor = Bg; ForeColor = Fg;
        Font = new Font("Segoe UI", 9f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;

        _canvas = new KeyboardCanvas(_engine) { Location = new Point(16, 16), Size = new Size(16 * 56 + 24, (int)(KeyLayout.Height * 56) + 24) };
        _canvas.PaintKey += (idx, button) =>
        {
            if (button == MouseButtons.Right) PickColor(idx);
            else PaintKey(idx);
        };
        Controls.Add(_canvas);

        int y = _canvas.Bottom + 16, x = 16;
        var controlsPanel = new Panel { Location = new Point(16, y), Size = new Size(_canvas.Width, 150), BackColor = PanelBg };
        Controls.Add(controlsPanel);

        foreach (EffectKind e in Enum.GetValues<EffectKind>()) _effect.Items.Add(AppSettings.DisplayName(e));
        _effect.BackColor = Bg; _effect.ForeColor = Fg;
        _effect.SelectedIndexChanged += (_, _) => { if (!_syncing) _engine.Update(s => s.Effect = (EffectKind)_effect.SelectedIndex); };

        _c1.Click += (_, _) => ChooseColor(true);
        _c2.Click += (_, _) => ChooseColor(false);

        _speed.Scroll += (_, _) => { if (!_syncing) _engine.Update(s => s.Speed = _speed.Value); };
        _bright.Scroll += (_, _) => { if (!_syncing) _engine.Update(s => s.Brightness = _bright.Value); };
        _bright.BackColor = _speed.BackColor = PanelBg;

        // Row 1: effect + colours + palette
        x = 14; int r1 = 14;
        controlsPanel.Controls.Add(Caption("Effect", x, r1 + 4)); x += 50;
        _effect.Location = new Point(x, r1); controlsPanel.Controls.Add(_effect); x += 230;
        controlsPanel.Controls.Add(Caption("Colour 1", x, r1 + 4)); x += 58;
        _c1.Location = new Point(x, r1 - 1); controlsPanel.Controls.Add(_c1); x += 46;
        controlsPanel.Controls.Add(Caption("Colour 2", x, r1 + 4)); x += 58;
        _c2.Location = new Point(x, r1 - 1); controlsPanel.Controls.Add(_c2); x += 56;
        foreach (var pc in Palette)
        {
            var sw = new Button { BackColor = pc, FlatStyle = FlatStyle.Flat, Size = new Size(24, 24), Location = new Point(x, r1 + 1), TabStop = false };
            sw.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 90);
            var colour = pc;
            sw.MouseUp += (_, e) => _engine.Update(s => { if (e.Button == MouseButtons.Right) s.Color2 = Colors.ToHex(colour); else s.Color1 = Colors.ToHex(colour); });
            new ToolTip().SetToolTip(sw, "Left-click: colour 1 · Right-click: colour 2");
            controlsPanel.Controls.Add(sw);
            x += 28;
        }

        // Row 2: speed + brightness
        x = 14; int r2 = 58;
        controlsPanel.Controls.Add(Caption("Speed", x, r2 + 4)); x += 50;
        _speed.Location = new Point(x, r2); controlsPanel.Controls.Add(_speed); x += 205;
        _speedVal.Location = new Point(x, r2 + 4); controlsPanel.Controls.Add(_speedVal); x += 50;
        controlsPanel.Controls.Add(Caption("Brightness", x, r2 + 4)); x += 75;
        _bright.Location = new Point(x, r2); controlsPanel.Controls.Add(_bright); x += 205;
        _brightVal.Location = new Point(x, r2 + 4); controlsPanel.Controls.Add(_brightVal);

        // Row 3: custom tools + options
        x = 14; int r3 = 102;
        var fill = FlatButton("Fill all with colour 1", x, r3); controlsPanel.Controls.Add(fill); x += fill.Width + 8;
        fill.Click += (_, _) => _engine.Update(s =>
        {
            s.Effect = EffectKind.Custom;
            foreach (var k in KeyLayout.Keys) s.CustomKeys[k.Slot] = s.Color1;
        });
        var clear = FlatButton("Clear all", x, r3); controlsPanel.Controls.Add(clear); x += clear.Width + 20;
        clear.Click += (_, _) => _engine.Update(s => { s.Effect = EffectKind.Custom; s.CustomKeys.Clear(); });
        _paintKeys.Location = new Point(x, r3 + 5); controlsPanel.Controls.Add(_paintKeys); x += 190;
        _autostart.Location = new Point(x, r3 + 5); controlsPanel.Controls.Add(_autostart);
        _autostart.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            try { Autostart.Enabled = _autostart.Checked; } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
        };

        _hint.Location = new Point(16, controlsPanel.Bottom + 10);
        _status.Location = new Point(16, controlsPanel.Bottom + 32);
        Controls.Add(_hint); Controls.Add(_status);
        ClientSize = new Size(_canvas.Right + 16, controlsPanel.Bottom + 60);

        _engine.SettingsChanged += OnSettingsChanged;
        _timer.Tick += (_, _) => { if (WindowState != FormWindowState.Minimized) _canvas.Invalidate(); };
        _timer.Start();
        SyncFromSettings();
        RefreshStatus();
    }

    // Closing the window only closes the editor; the app keeps running in the tray.
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _engine.SettingsChanged -= OnSettingsChanged;
        _timer.Stop();
        base.OnFormClosing(e);
    }

    private void OnSettingsChanged()
    {
        if (IsHandleCreated && !IsDisposed) BeginInvoke(SyncFromSettings);
    }

    public void RefreshStatus()
    {
        if (IsDisposed) return;
        _status.Text = (_engine.Connected ? "● " : "○ ") + _engine.Status + "     Settings: " + AppSettings.FilePath;
        _status.ForeColor = _engine.Connected ? Color.FromArgb(90, 210, 120) : Color.FromArgb(230, 160, 60);
    }

    private void SyncFromSettings()
    {
        if (IsDisposed) return;
        var s = _engine.Settings;
        _syncing = true;
        try
        {
            _effect.SelectedIndex = (int)s.Effect;
            _c1.BackColor = Colors.Parse(s.Color1, Color.White);
            _c2.BackColor = Colors.Parse(s.Color2, Color.Black);
            _speed.Value = s.Speed; _speedVal.Text = s.Speed.ToString();
            _bright.Value = s.Brightness; _brightVal.Text = s.Brightness + "%";
            _autostart.Checked = Autostart.Enabled;
            _hint.Text = s.Effect switch
            {
                EffectKind.Static => "Whole keyboard in colour 1.  Click a key to start painting per-key.",
                EffectKind.Custom => "Left-click/drag to paint keys with colour 1 · Right-click a key to pick its colour.",
                EffectKind.Gradient => "Left-to-right blend from colour 1 to colour 2.",
                EffectKind.Breathing => "Fades in and out, alternating colour 1 and colour 2.  Speed sets the pace.",
                EffectKind.ColorCycle => "Whole keyboard cycles through the rainbow.",
                EffectKind.RainbowWave => "Rainbow wave sweeping across the keys.",
                EffectKind.Reactive => "Keys flash colour 1 when pressed and fade back to colour 2.",
                EffectKind.Ripple => "Each keypress sends a colour-1 ripple across a colour-2 background.",
                _ => "Lighting off.",
            };
        }
        finally { _syncing = false; }
    }

    private void ChooseColor(bool first)
    {
        var s = _engine.Settings;
        using var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Colors.Parse(first ? s.Color1 : s.Color2, Color.White) };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var hex = Colors.ToHex(dlg.Color);
        _engine.Update(x => { if (first) x.Color1 = hex; else x.Color2 = hex; });
    }

    private void PaintKey(int idx)
    {
        if (idx < 0) return;
        Color[] current;
        lock (_engine.Preview) current = (Color[])_engine.Preview.Clone();
        _engine.Update(s =>
        {
            if (s.Effect != EffectKind.Custom)
            {
                // Start the custom map from whatever is showing right now (only if the map is empty).
                if (s.CustomKeys.Count == 0)
                    for (int i = 0; i < KeyLayout.Keys.Count; i++) s.CustomKeys[KeyLayout.Keys[i].Slot] = Colors.ToHex(current[i]);
                s.Effect = EffectKind.Custom;
            }
            s.CustomKeys[KeyLayout.Keys[idx].Slot] = s.Color1;
        });
    }

    private void PickColor(int idx)
    {
        if (idx < 0) return;
        Color c;
        lock (_engine.Preview) c = _engine.Preview[idx];
        _engine.Update(s => s.Color1 = Colors.ToHex(c));
    }

    /// <summary>Called from the global hook when a physical key goes down.</summary>
    public void OnPhysicalKey(int idx)
    {
        if (idx < 0 || IsDisposed || !_paintKeys.Checked || ActiveForm != this) return;
        PaintKey(idx);
        _canvas.Flash(idx);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // While "paint by pressing keys" is on, keystrokes paint instead of driving the controls.
        if (_paintKeys.Checked && (keyData & Keys.Alt) == 0) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static Button SwatchButton()
    {
        var b = new Button { Size = new Size(34, 26), FlatStyle = FlatStyle.Flat, TabStop = false };
        b.FlatAppearance.BorderColor = Color.FromArgb(120, 120, 130);
        return b;
    }

    private static Button FlatButton(string text, int x, int y)
    {
        var b = new Button { Text = text, Location = new Point(x, y), AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Bg, ForeColor = Fg, Height = 28 };
        b.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 90);
        return b;
    }

    private static Label Caption(string text, int x, int y) => new() { Text = text, AutoSize = true, Location = new Point(x, y), ForeColor = Dim };
}

/// <summary>Draws the keyboard with live colours and turns mouse input into key picks.</summary>
public sealed class KeyboardCanvas : Control
{
    private readonly LightingEngine _engine;
    private readonly Color[] _colors = new Color[KeyLayout.Keys.Count];
    private readonly Dictionary<int, long> _flash = new();
    private readonly Font _font = new("Segoe UI", 8.5f, FontStyle.Bold);
    private readonly StringFormat _fmt = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    private int _hover = -1, _lastPainted = -1;
    private bool _dragging;
    public event Action<int, MouseButtons>? PaintKey;

    public KeyboardCanvas(LightingEngine engine)
    {
        _engine = engine;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(14, 14, 17);
        Cursor = Cursors.Hand;
    }

    private float Unit => (Width - 24) / KeyLayout.Width;

    private RectangleF KeyRect(KeyDef k)
    {
        float u = Unit;
        return new RectangleF(12 + k.X * u + 3, 12 + k.Y * u + 3, k.W * u - 6, u - 6);
    }

    private int HitTest(Point p)
    {
        for (int i = 0; i < KeyLayout.Keys.Count; i++)
            if (KeyRect(KeyLayout.Keys[i]).Contains(p)) return i;
        return -1;
    }

    public void Flash(int idx) => _flash[idx] = Environment.TickCount64;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        lock (_engine.Preview) Array.Copy(_engine.Preview, _colors, _colors.Length);
        double bright = 0.25 + 0.75 * _engine.Brightness / 100.0;   // dim the preview a bit with brightness

        using (var frame = AppIcon.Rounded(new RectangleF(2, 2, Width - 5, Height - 5), 14))
        using (var pen = new Pen(Color.FromArgb(50, 50, 58), 2))
            g.DrawPath(pen, frame);

        var font = _font; var fmt = _fmt;
        long now = Environment.TickCount64;

        for (int i = 0; i < KeyLayout.Keys.Count; i++)
        {
            var k = KeyLayout.Keys[i];
            var r = KeyRect(k);
            var c = Colors.Scale(_colors[i], bright);
            using var path = AppIcon.Rounded(r, 6);
            using (var fillBrush = new SolidBrush(c))
                g.FillPath(fillBrush, path);

            bool flash = _flash.TryGetValue(i, out var ft) && now - ft < 300;
            using (var border = new Pen(i == _hover || flash ? Color.White : Color.FromArgb(70, 0, 0, 0), i == _hover || flash ? 2f : 1f))
                g.DrawPath(border, path);

            double lum = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
            using var tb = new SolidBrush(lum > 150 ? Color.FromArgb(220, 15, 15, 20) : Color.FromArgb(235, 240, 240, 245));
            g.DrawString(k.Label, font, tb, r, fmt);
        }

        // Control dial (not lit)
        float u = Unit;
        var knob = new RectangleF(12 + KeyLayout.KnobX * u + 6, 12 + KeyLayout.KnobY * u + 6, u - 12, u - 12);
        using (var kb = new LinearGradientBrush(knob, Color.FromArgb(90, 90, 98), Color.FromArgb(30, 30, 34), 60f))
            g.FillEllipse(kb, knob);
        using (var kp = new Pen(Color.FromArgb(110, 110, 120)))
            g.DrawEllipse(kp, knob);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        int idx = HitTest(e.Location);
        if (idx < 0) return;
        _dragging = e.Button == MouseButtons.Left;
        _lastPainted = idx;
        PaintKey?.Invoke(idx, e.Button);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = HitTest(e.Location);
        _hover = idx;
        if (_dragging && idx >= 0 && idx != _lastPainted)
        {
            _lastPainted = idx;
            PaintKey?.Invoke(idx, MouseButtons.Left);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e) { _dragging = false; _lastPainted = -1; }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; _dragging = false; }
}
