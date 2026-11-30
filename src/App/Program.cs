namespace LightweightRgb;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool trayOnly = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));

        // Single instance: a second launch just asks the running one to open its editor.
        using var mutex = new Mutex(true, @"Local\LightweightRGB.SingleInstance", out bool first);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LightweightRGB.Show");
        if (!first)
        {
            if (!trayOnly) showSignal.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        var app = new TrayApp(showEditor: !trayOnly);
        var wait = ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) => app.RequestShowEditor(), null, Timeout.Infinite, false);
        Application.Run(app);
        wait.Unregister(null);
    }
}
