using Microsoft.Win32;
using System.Diagnostics;

namespace DesktopClock;

static class ClockReset
{
    public static bool Execute()
    {
        var processes = Process.GetProcessesByName("DesktopClock");
        try
        {
            if (processes.Any(process => process.Id != Environment.ProcessId)) return false;
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
        using var key = Registry.CurrentUser.OpenSubKey(ClockApplicationContext.RunKey, writable: true);
        return Reset(SettingsService.Folder, key, ClockInstances.Running);
    }

    internal static bool Reset(string folder, RegistryKey? startup, Func<string, bool> running)
    {
        var profiles = SettingsService.Profiles(folder).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var startupNames = new List<string>();
        if (startup != null)
        {
            foreach (string name in startup.GetValueNames())
            {
                string? id = name.Equals("DesktopClock", StringComparison.OrdinalIgnoreCase)
                    ? ClockInstances.Default
                    : name.StartsWith("DesktopClock.", StringComparison.OrdinalIgnoreCase)
                        ? name["DesktopClock.".Length..] : null;
                if (id == null || (id != ClockInstances.Default && !Guid.TryParseExact(id, "N", out _))) continue;
                startupNames.Add(name);
                profiles.Add(id);
            }
        }
        if (Directory.Exists(folder))
        {
            foreach (string file in Directory.EnumerateFiles(folder, "settings.*.json.tmp"))
            {
                string name = Path.GetFileName(file);
                string id = name["settings.".Length..^".json.tmp".Length];
                if (Guid.TryParseExact(id, "N", out _)) profiles.Add(id);
            }
        }

        if (profiles.Any(running)) return false;

        if (startup != null)
            foreach (string name in startupNames) startup.DeleteValue(name, false);
        if (Directory.Exists(folder))
        {
            foreach (string id in profiles)
            {
                string path = SettingsService.PathFor(id, folder);
                File.Delete(path);
                File.Delete(path + ".tmp");
            }
        }
        return true;
    }
}
