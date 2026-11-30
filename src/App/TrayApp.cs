using Microsoft.Win32;

namespace LightweightRgb;

public sealed class TrayApp : ApplicationContext
{
    private readonly LightingEngine _engine;
    private readonly NotifyIcon _tray;
    private readonly Control _ui = new();   // marshals background events onto the UI thread
    private EditorForm? _editor;
    private KeyboardHook? _hook;

    public TrayApp(bool showEditor)
    {
        _ui.CreateControl();
        var settings = AppSettings.Load();
        if (!settings.FirstRunDone)
        {
            // First run: ask before adding anything to Windows startup.
            var answer = MessageBox.Show(
                "Start Lightweight RGB automatically when you sign in to Windows?\n\n" +
                "That's what keeps your lighting after a restart. You can change this any time from the tray icon.",
                "Lightweight RGB", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer == DialogResult.Yes)
            {
                try { Autostart.Enabled = true; } catch { }
            }
            settings.FirstRunDone = true;
            try { settings.Save(); } catch { }
            showEditor = true;
        }
        else if (Autostart.IsRegisteredElsewhere)
        {
            try { Autostart.Enabled = true; } catch { }   // exe moved: keep the Run entry pointing at us
        }

        _engine = new LightingEngine(settings);
        _engine.StatusChanged += () => Ui(UpdateStatus);
        _engine.SettingsChanged += () => Ui(UpdateHook);

        _tray = new NotifyIcon { Icon = AppIcon.Create(), Text = "Lightweight RGB", Visible = true, ContextMenuStrip = new ContextMenuStrip() };
        _tray.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowEditor(); };
        BuildMenu();

        SystemEvents.PowerModeChanged += OnPower;
        SystemEvents.SessionEnding += (_, _) => _engine.Dispose();
        UpdateHook();
        if (showEditor) ShowEditor();
    }

    public LightingEngine Engine => _engine;

    /// <summary>Thread-safe: open the editor (used when the exe is launched a second time).</summary>
    public void RequestShowEditor() => Ui(ShowEditor);

    /// <summary>Thread-safe: exit the app and hand the keyboard back (used by "--exit").</summary>
    public void RequestExit() => Ui(ExitThread);

    private void Ui(Action a)
    {
        try { if (_ui.IsHandleCreated) _ui.BeginInvoke(a); } catch { }
    }

    private void OnPower(object? s, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend) _engine.Pause();
        else if (e.Mode == PowerModes.Resume) _engine.Resume();
    }

    private void UpdateStatus()
    {
        var text = "Lightweight RGB: " + _engine.Status;
        _tray.Text = text.Length > 63 ? text[..63] : text;
        _editor?.RefreshStatus();
    }

    /// <summary>Install the global key hook only when something needs it.</summary>
    public void UpdateHook()
    {
        bool need = Effects.UsesKeypresses(_engine.Effect) || (_editor is { Visible: true });
        if (need && _hook == null)
        {
            _hook = new KeyboardHook();
            _hook.KeyDown += vk =>
            {
                int idx = KeyLayout.IndexOfVk(vk);
                _engine.KeyPressed(idx);
                _editor?.OnPhysicalKey(idx);
            };
        }
        else if (!need && _hook != null) { _hook.Dispose(); _hook = null; }
    }

    private void BuildMenu()
    {
        var m = _tray.ContextMenuStrip!;
        m.Items.Clear();
        var s = _engine.Settings;

        m.Items.Add(new ToolStripMenuItem(_engine.Status) { Enabled = false });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Open editor…", null, (_, _) => ShowEditor()).Font = new Font(m.Font, FontStyle.Bold);

        var effects = new ToolStripMenuItem("Effect");
        foreach (EffectKind e in Enum.GetValues<EffectKind>())
        {
            var item = new ToolStripMenuItem(AppSettings.DisplayName(e)) { Checked = s.Effect == e };
            item.Click += (_, _) => _engine.Update(x => x.Effect = e);
            effects.DropDownItems.Add(item);
        }
        m.Items.Add(effects);

        var bright = new ToolStripMenuItem("Brightness");
        foreach (int b in new[] { 100, 75, 50, 25, 10 })
        {
            var item = new ToolStripMenuItem($"{b}%") { Checked = s.Brightness == b };
            item.Click += (_, _) => _engine.Update(x => x.Brightness = b);
            bright.DropDownItems.Add(item);
        }
        m.Items.Add(bright);

        m.Items.Add(new ToolStripSeparator());
        var auto = new ToolStripMenuItem("Start with Windows") { Checked = Autostart.Enabled };
        auto.Click += (_, _) => { try { Autostart.Enabled = !Autostart.Enabled; } catch (Exception ex) { MessageBox.Show(ex.Message); } };
        m.Items.Add(auto);
        m.Items.Add("Exit (keyboard returns to its own lighting)", null, (_, _) => ExitThread());
    }

    public void ShowEditor()
    {
        if (_editor == null || _editor.IsDisposed)
        {
            _editor = new EditorForm(this);
            _editor.VisibleChanged += (_, _) => UpdateHook();
            _editor.FormClosed += (_, _) => { _editor = null; UpdateHook(); GC.Collect(); };
        }
        _editor.Show();
        if (_editor.WindowState == FormWindowState.Minimized) _editor.WindowState = FormWindowState.Normal;
        _editor.Activate();
    }

    protected override void ExitThreadCore()
    {
        SystemEvents.PowerModeChanged -= OnPower;
        _editor?.Close();
        _hook?.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _engine.Dispose();      // hands the keyboard back to hardware mode
        base.ExitThreadCore();
    }
}
