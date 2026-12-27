using System.Security.Cryptography;
using System.Text;

namespace DesktopClock;

static class ClockInstances
{
    public const string Default = "default";

    public static bool Valid(string id) => id == Default || Guid.TryParseExact(id, "N", out _);

    public static string InstanceName(string id) => id == Default
        ? @"Local\DesktopClock.SingleInstance" : $@"Local\DesktopClock.Instance.{id}";

    public static string RequestName(string id) => id == Default
        ? @"Local\DesktopClock.Settings" : $@"Local\DesktopClock.Settings.{id}";

    public static string StartupName(string id) => id == Default ? "DesktopClock" : $"DesktopClock.{id}";

    static string DisplayName(string display) => @"Local\DesktopClock.Display." +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(display.ToUpperInvariant())));

    public static bool Running(string id)
    {
        if (!EventWaitHandle.TryOpenExisting(RequestName(id), out var request)) return false;
        request.Dispose();
        return true;
    }

    public static Mutex? ClaimDisplay(string display)
    {
        var mutex = new Mutex(false, DisplayName(display));
        try
        {
            try
            {
                if (!mutex.WaitOne(0)) { mutex.Dispose(); return null; }
            }
            catch (AbandonedMutexException) { }
            return mutex;
        }
        catch
        {
            mutex.Dispose();
            throw;
        }
    }

    public static void ReleaseDisplay(Mutex? mutex)
    {
        if (mutex == null) return;
        mutex.ReleaseMutex();
        mutex.Dispose();
    }
}
