namespace LightweightRgb;

internal static class Program
{
    private const string InstanceName = @"Local\LightweightRGB.SingleInstance";
    private const string ShowSignalName = @"Local\LightweightRGB.Show";
    private const string ExitSignalName = @"Local\LightweightRGB.Exit";

    [STAThread]
    private static void Main(string[] args)
    {
        bool Has(string flag) => args.Any(a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));

        // "--exit" closes a running copy; the installer uses it before updating or uninstalling.
        if (Has("--exit"))
        {
            ExitRunningCopy();
            return;
        }

        bool trayOnly = Has("--tray");

        // Single instance: a second launch just asks the running one to open its editor.
        using var instance = new Mutex(true, InstanceName, out bool first);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        if (!first)
        {
            if (!trayOnly) showSignal.Set();
            return;
        }
        using var exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ExitSignalName);

        ApplicationConfiguration.Initialize();
        var app = new TrayApp(showEditor: !trayOnly);
        var showWait = ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) => app.RequestShowEditor(), null, Timeout.Infinite, false);
        var exitWait = ThreadPool.RegisterWaitForSingleObject(exitSignal, (_, _) => app.RequestExit(), null, Timeout.Infinite, true);
        Application.Run(app);
        showWait.Unregister(null);
        exitWait.Unregister(null);
        instance.ReleaseMutex();   // lets a waiting "--exit" know the keyboard has been handed back
    }

    /// <summary>Asks a running copy to exit, then waits (up to 10 s) until it has handed the keyboard back.</summary>
    private static void ExitRunningCopy()
    {
        if (!EventWaitHandle.TryOpenExisting(ExitSignalName, out var exitSignal)) return;   // nothing running
        using (exitSignal) exitSignal.Set();
        if (!Mutex.TryOpenExisting(InstanceName, out var instance)) return;
        using (instance)
        {
            try
            {
                if (instance.WaitOne(TimeSpan.FromSeconds(10))) instance.ReleaseMutex();
            }
            catch (AbandonedMutexException)
            {
                // The app ended without releasing it. It has still exited, which is what we wanted.
            }
        }
    }
}
