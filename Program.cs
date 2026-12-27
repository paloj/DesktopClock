using System.Security.Principal;

namespace DesktopClock;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var identity = WindowsIdentity.GetCurrent();
        string sid = identity.User?.Value ?? throw new InvalidOperationException("Could not identify the Windows user.");
        using var lifecycle = new Mutex(false, $@"Global\DesktopClock.Lifecycle.{sid}");
        bool locked = false;
        try
        {
            try { locked = lifecycle.WaitOne(); }
            catch (AbandonedMutexException) { locked = true; }
            if (args.Length == 1 && (args[0].Equals("-reset", StringComparison.OrdinalIgnoreCase) ||
                                     args[0].Equals("--reset", StringComparison.OrdinalIgnoreCase)))
            {
                string message;
                int result;
                try
                {
                    bool reset = ClockReset.Execute();
                    message = reset ? "All clock settings and startup entries have been removed." :
                        "No settings were removed. Exit every Desktop Clock instance from its tray icon before resetting.";
                    result = reset ? 0 : 1;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or
                                          System.Security.SecurityException or InvalidOperationException)
                {
                    message = "Reset failed. Some settings may already have been removed.\n\n" + e.Message;
                    result = 1;
                }
                lifecycle.ReleaseMutex();
                locked = false;
                MessageBox.Show(message, "Desktop Clock", MessageBoxButtons.OK,
                    result == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                return result;
            }
            string id = args.Length == 0 ? ClockInstances.Default :
                args.Length == 2 && args[0] == "--instance" && ClockInstances.Valid(args[1])
                    ? args[1] : "";
            if (id == "" || (id != ClockInstances.Default && !File.Exists(SettingsService.PathFor(id))))
            {
                MessageBox.Show("Invalid clock instance arguments or missing clock settings.",
                    "Desktop Clock", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            using var mutex = new Mutex(false, ClockInstances.InstanceName(id));
            bool first;
            try { first = mutex.WaitOne(0); }
            catch (AbandonedMutexException) { first = true; }
            using var request = new EventWaitHandle(false, EventResetMode.AutoReset, ClockInstances.RequestName(id));
            if (!first)
            {
                request.Set();
                return 0;
            }
            lifecycle.ReleaseMutex();
            locked = false;
            using var context = new ClockApplicationContext(id);
            var wait = ThreadPool.RegisterWaitForSingleObject(request, (_, _) =>
                context.RequestSettings(), null, Timeout.Infinite, false);
            try { Application.Run(context); }
            finally { wait.Unregister(null); mutex.ReleaseMutex(); }
            return 0;
        }
        finally
        {
            if (locked) lifecycle.ReleaseMutex();
        }
    }
}
