using DesktopClock;
using Microsoft.Win32;

static partial class Tests
{
    static void TestReset()
    {
        string id = Guid.NewGuid().ToString("N");
        string orphan = Guid.NewGuid().ToString("N");
        string startupOnly = Guid.NewGuid().ToString("N");
        string folder = Path.Combine(Path.GetTempPath(), "DesktopClockResetTest-" + Guid.NewGuid().ToString("N"));
        string registryPath = @"Software\DesktopClockResetTest-" + Guid.NewGuid().ToString("N");
        string original = SettingsService.PathFor(ClockInstances.Default, folder);
        string profile = SettingsService.PathFor(id, folder);
        string orphanTemp = SettingsService.PathFor(orphan, folder) + ".tmp";
        string unrelated = Path.Combine(folder, "settings.notes.json");
        string source = Path.Combine(folder, "widget-source.txt");
        var files = new[] { original, original + ".tmp", profile, orphanTemp, unrelated, source };
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string file in files) File.WriteAllText(file, "test");
            using (var key = Registry.CurrentUser.CreateSubKey(registryPath))
            {
                key.SetValue("DesktopClock", "original");
                key.SetValue(ClockInstances.StartupName(id), "profile");
                key.SetValue(ClockInstances.StartupName(startupOnly), "missing profile");
                key.SetValue("DesktopClock.notes", "unrelated");
                Check(!ClockReset.Reset(folder, key, current => current == id),
                    "Reset refuses while a clock is running");
                Check(!ClockReset.Reset(folder, key, current => current == startupOnly),
                    "Reset detects a running startup profile even if its file is missing");
                Check(files.All(File.Exists) && key.GetValue("DesktopClock") != null &&
                    key.GetValue(ClockInstances.StartupName(id)) != null,
                    "A refused reset leaves settings and startup untouched");

                Check(ClockReset.Reset(folder, key, _ => false), "Reset succeeds when all clocks are closed");
                Check(!File.Exists(original) && !File.Exists(original + ".tmp") &&
                    !File.Exists(profile) && !File.Exists(orphanTemp),
                    "Reset removes every clock profile and its temporary file");
                Check(key.GetValue("DesktopClock") == null && key.GetValue(ClockInstances.StartupName(id)) == null &&
                    key.GetValue(ClockInstances.StartupName(startupOnly)) == null,
                    "Reset removes each clock startup entry");
                Check(File.Exists(unrelated) && File.Exists(source) && key.GetValue("DesktopClock.notes") != null,
                    "Reset preserves unrelated files and startup entries");
                Check(ClockReset.Reset(folder, key, _ => false), "Reset is repeatable");
            }
        }
        finally
        {
            foreach (string file in files) File.Delete(file);
            Directory.Delete(folder);
            Registry.CurrentUser.DeleteSubKey(registryPath, false);
        }
        Check(ClockReset.Reset(Path.Combine(folder, "missing"), null, _ => false),
            "Reset succeeds when no settings folder exists");
        Check(!ClockReset.Reset(Path.Combine(folder, "missing"), null, id => id == ClockInstances.Default),
            "Reset detects the original running clock even without a settings folder");
        Console.WriteLine("Reset tests passed.");
    }
}
