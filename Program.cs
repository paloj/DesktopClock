namespace DesktopClock;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, @"Local\DesktopClock.SingleInstance", out bool first);
        using var request = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DesktopClock.Settings");
        if (!first)
        {
            request.Set();
            return;
        }
        using var context = new ClockApplicationContext();
        var wait = ThreadPool.RegisterWaitForSingleObject(request, (_, _) =>
            context.RequestSettings(), null, Timeout.Infinite, false);
        try { Application.Run(context); }
        finally { wait.Unregister(null); }
    }
}
