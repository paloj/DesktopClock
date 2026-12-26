using DesktopClock;
using System.Diagnostics;

static partial class Tests
{
    static void TestMultiDisplay()
    {
        string prefix = Guid.NewGuid().ToString("N");
        string a = prefix + "-a", b = prefix + "-b";
        using var claimed = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        Exception workerError = null;
        var thread = new Thread(() =>
        {
            try
            {
                var lease = ClockInstances.ClaimDisplay(a);
                if (lease == null) throw new Exception("Could not claim test display");
                claimed.Set();
                finish.Wait();
                ClockInstances.ReleaseDisplay(lease);
            }
            catch (Exception e) { workerError = e; claimed.Set(); }
        });
        thread.Start();
        try
        {
            Check(claimed.Wait(TimeSpan.FromSeconds(5)) && workerError == null, "Display lease acquired");
            Check(ClockInstances.ClaimDisplay(a.ToUpperInvariant()) == null, "Display claim is case insensitive and exclusive");
            var other = ClockInstances.ClaimDisplay(b);
            Check(other != null, "Independent display can be claimed");
            ClockInstances.ReleaseDisplay(other);

            var first = new DisplayInfo(a, "DISPLAY1 · Test", new(0, 0, 640, 480), true);
            var second = new DisplayInfo(b, "DISPLAY2 · Test", new(640, 0, 640, 480), false);
            var third = new DisplayInfo(prefix + "-c", "DISPLAY3 · Test", new(1280, 0, 640, 480), false);
            var fourth = new DisplayInfo(prefix + "-d", "DISPLAY4 · Test", new(1920, 0, 640, 480), false);
            DisplayInfo[] connected = [first, second, third, fourth];
            using var context = new ClockApplicationContext(new() { Display = b, Enabled = false }, _ => { },
                () => connected, instanceId: Guid.NewGuid().ToString("N"));
            Check(context.ResolveDisplay(new() { Display = a }) == null &&
                context.ResolveDisplay(new() { Display = b }) == second,
                "Rendering and dashboard cannot use a display owned by another clock");
            context.TrayMenu.Show(Cursor.Position);
            Application.DoEvents();
            var select = (ToolStripMenuItem)context.TrayMenu.Items.Cast<ToolStripItem>()
                .Single(i => i.Text == "Select display");
            Check(!select.DropDownItems[0].Enabled && select.DropDownItems[1].Enabled,
                "Display menu prevents moving to another clock's display");
            var add = (ToolStripMenuItem)context.TrayMenu.Items.Cast<ToolStripItem>()
                .Single(i => i.Text == "Add clock on display");
            Check(!add.DropDownItems[0].Enabled && !add.DropDownItems[1].Enabled &&
                add.DropDownItems[2].Enabled && add.DropDownItems[3].Enabled,
                "Add clock prevents duplicates and permits any unused display");
            context.TrayMenu.Close();
            connected = [first, third, fourth];
            context.Detect();
            Check(context.ResolveDisplay(new() { Display = b }) == null, "Disconnected display remains unavailable");
            connected = [first, second, third, fourth];
            context.Detect();
            Check(context.ResolveDisplay(new() { Display = b }) == second, "Clock returns to its reconnected display");
        }
        finally
        {
            finish.Set();
            Check(thread.Join(TimeSpan.FromSeconds(5)), "Display lease worker stopped");
        }
        Check(workerError == null, "Display lease worker completed");
        var reclaimed = ClockInstances.ClaimDisplay(a);
        Check(reclaimed != null, "Display can be reclaimed after exit");
        ClockInstances.ReleaseDisplay(reclaimed);

        string crossProcess = prefix + "-process";
        var start = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false,
            RedirectStandardInput = true, RedirectStandardOutput = true };
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(Tests).Assembly.Location);
        start.ArgumentList.Add("--hold-display");
        start.ArgumentList.Add(crossProcess);
        using (var process = Process.Start(start))
        {
            var ready = process.StandardOutput.ReadLineAsync();
            Check(ready.Wait(TimeSpan.FromSeconds(5)) && ready.Result == "CLAIMED", "Other process claimed display");
            Check(ClockInstances.ClaimDisplay(crossProcess) == null, "Display claim excludes another process");
            process.StandardInput.WriteLine();
            Check(process.WaitForExit(5000) && process.ExitCode == 0, "Other process released display");
        }
        reclaimed = ClockInstances.ClaimDisplay(crossProcess);
        Check(reclaimed != null, "Display is available after other process exits");
        ClockInstances.ReleaseDisplay(reclaimed);

        var settings = new ClockSettings { VisibilityKey = Keys.Control | Keys.Shift | Keys.F6 };
        Check(SettingsService.Parse(System.Text.Json.JsonSerializer.Serialize(settings)).VisibilityKey == settings.VisibilityKey,
            "Visibility hotkey persists independently");
        Check(SettingsService.Parse("{}").VisibilityKey == DashboardKey.Default,
            "Existing settings retain their visibility hotkey");
        Check(ClockInstances.StartupName(ClockInstances.Default) != ClockInstances.StartupName(prefix),
            "Clock startup entries are independent");

        using var firstClock = new ClockForm(() => { });
        using var secondClock = new ClockForm(() => { });
        firstClock.Initialize();
        secondClock.Initialize();
        Keys binding = Keys.None;
        foreach (Keys key in new[] { Keys.F11, Keys.F10, Keys.F9, Keys.F8, Keys.F7, Keys.F6 })
        {
            var candidate = Keys.Control | Keys.Alt | Keys.Shift | key;
            if (firstClock.SetHotkey(candidate)) { binding = candidate; break; }
        }
        Check(binding != Keys.None, "An unused test hotkey is available");
        Check(!secondClock.SetHotkey(binding), "Another clock cannot claim the same hotkey");
        Check(firstClock.SetHotkey(Keys.None) && secondClock.SetHotkey(binding),
            "Released hotkey can be used by another clock");
        secondClock.SetHotkey(Keys.None);
        Console.WriteLine("Multi-display tests passed.");
    }
}
