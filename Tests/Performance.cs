using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using DesktopClock;

// Run each scenario in a fresh process. Keep art captures, help and editor initialization
// out of the default clock's working set. Collections are for retention snapshots only.
static class Performance
{
    [DllImport("user32.dll")] static extern int GetGuiResources(nint process, int flags);
    static readonly Process Self = Process.GetCurrentProcess();
    static readonly Stopwatch Wall = Stopwatch.StartNew();
    static string mode = "";
    static int paints;
    static void Sample(string phase, int count, bool collect = false)
    {
        if (collect)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        Self.Refresh();
        var gdi = GetGuiResources(Self.Handle, 0);
        var user = GetGuiResources(Self.Handle, 1);
        Console.WriteLine(string.Join(',', mode, phase, count, paints, Wall.ElapsedMilliseconds,
            (long)Self.TotalProcessorTime.TotalMilliseconds, Self.WorkingSet64, Self.PrivateMemorySize64,
            Self.PeakWorkingSet64, GC.GetTotalMemory(false), GC.GetTotalAllocatedBytes(true),
            Self.HandleCount, gdi, user, GC.CollectionCount(0), GC.CollectionCount(2)));
    }

    [DllImport("user32.dll")]
    static extern uint MsgWaitForMultipleObjectsEx(uint count, nint handles, uint timeout, uint mask, uint flags);
    sealed class Counter(nint window) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.HWnd == window && m.Msg == 15) paints++;
            return false;
        }
    }

    static void Pump(int milliseconds)
    {
        long stop = Environment.TickCount64 + milliseconds;
        while (true)
        {
            Application.DoEvents();
            long left = stop - Environment.TickCount64;
            if (left <= 0) break;
            MsgWaitForMultipleObjectsEx(0, 0, (uint)left, 0x04FF, 4);
        }
    }

    static ClockSettings Basic() => new()
    {
        Style = ClockStyle.ModernMinimal, Size = 64, GlobalScale = 100, Seconds = true,
        Glow = 0, SegmentBackgroundGlow = 0, Wear = 0, InsideWear = 0, FadeInMs = 0, FadeOutMs = 0,
        BackgroundOpacity = 100, Dashboard = false, Date = false, Weekday = false, Shift = false, Use24Hour = true
    };

    public static void Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        mode = args[1];
        if (mode == "verify") { VerifyBand(); return; }
        int rounds = args.Length > 2 ? int.Parse(args[2]) : 5;
        int idleMs = args.Length > 3 ? int.Parse(args[3]) : 3000;
        var s = mode is "factory" or "factory4k" ? SettingsService.Parse("{}") : Basic();
        var size = new Size(1920,1080);
        int batch = 100;
        switch (mode)
        {
            case "factory": case "basic": break;
            case "minute": s.Seconds = false; break;
            case "factory4k": case "basic4k": size = new(3840,2160); break;
            case "thin": s.Style = ClockStyle.ThinMinimal; break;
            case "led":
                s.Style = ClockStyle.SevenSegment;
                s.Glow = 85; s.SegmentBackgroundGlow = 30; s.Wear = 30; s.InsideWear = 48;
                s.FadeInMs = 100; s.FadeOutMs = 220; s.Flicker = 60;
                s.Date = s.Weekday = s.AgeDate = true;
                break;
            case "flip":
                s.Style = ClockStyle.RetroFlip;
                s.Glow = 60; s.FlipBackgroundGlow = 40; s.FlipSpeed = 50;
                break;
            case "alpha4k": size = new(3840,2160); s.BackgroundOpacity = 35; batch = 25; break;
            case "dashboard":
            case "summon":
                s.Dashboard = true;
                s.SummonAnimation = new(Enabled: false);
                s.Shortcuts = Enumerable.Range(1, 12).Select(i => new ShortcutTile("Tile " + i, "https://example.org/" + i)).ToList();
                batch = mode == "summon" ? 20 : 100;
                break;
            case "widgets":
                s.Widgets = Enumerable.Range(1, 6).Select(i => new Widget { Glow = 25, Template = "CPU 52.3" }).ToList();
                batch = 30;
                break;
            case "tasks": s.TaskPanels = [new(),new() { Layout = TaskLayout.Grid }]; batch = 5; break;
            case "multi": case "cycle": batch = 15; break;
            case "editors": batch = 4; break;
            case "settings": batch = 5; break;
            case "watch": batch = 8; break;
            case "animation":
                s.Dashboard = true;
                s.Shortcuts = [new("Tools", "https://example.org")];
                batch = 3;
                break;
            case "hidden": s.Enabled = false; break;
            default: throw new ArgumentException("Unknown performance scenario: " + mode);
        }
        var screen = new DisplayInfo("test", "test", new Rectangle(new Point(-20000,-20000), size), true);
        Console.WriteLine("mode,phase,count,paints,ms,cpuMs,working,private,peak,managed,allocated,handles,gdi,user,gen0,gen2");
        using var context = new ClockApplicationContext(s, _ => {}, () => [screen]);
        var clock = Application.OpenForms.OfType<ClockForm>().SingleOrDefault();
        if (clock != null)
        {
            Application.AddMessageFilter(new Counter(clock.Handle));
            clock.TransparencyFailed += message => throw new Exception(message);
            clock.Refresh();
        }
        if (rounds == 0)
        {
            // Use the production message pump for long idle measurements.
            using var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            bool started = false;
            timer.Tick += (_, _) =>
            {
                if (!started)
                {
                    Sample("start", 0);
                    started = true;
                    timer.Interval = idleMs;
                    return;
                }
                Sample("idle", 0);
                timer.Stop();
                context.ExitThread();
            };
            timer.Start();
            Application.Run(context);
            return;
        }
        Pump(250);
        Sample("start", 0);
        Pump(idleMs);
        Sample("idle", 0);
        if (mode == "hidden") return;
        if (clock == null || !clock.Visible || clock.ClientSize != size) throw new Exception("Missing clock");
        // Windows can skip the paint of a completely occluded HWND. Force the
        // renderer to produce pixels in a buffer for these stress runs.
        bool render = mode is "factory" or "factory4k" or "basic" or "basic4k" or "minute" or "thin" or "led" or "flip" or "widgets" or "dashboard";
        bool compact = render && ClockBand.Supports(s);
        using var buffer = render && !compact ? new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb) : null;
        using var canvas = buffer != null ? Graphics.FromImage(buffer) : null;
        using var renderer = new ClockRenderer();
        var tiles = new TileStrip();
        if (render) tiles.Arrange(s, false, size, 96, 0);
        var date = new DateTime(2026,1,1);
        var alternate = s with { Style = ClockStyle.SevenSegment, Glow = 60, BackgroundOpacity = 25 };
        var other = screen with { Bounds = new(-20000,-20000,1280,720) };
        using var sources = mode == "watch" ? new WidgetSources(clock, _ => {}) : null;
        var feed = Path.Combine(AppContext.BaseDirectory, $"perf-{Environment.ProcessId}.txt");
        var live = new Widget { File = feed, Kind = WidgetKind.Text, Template = "{value}" };
        var portrait = new DisplayInfo("second", "second", new(-18000,-20000,1080,1920), false);
        void Step(int i)
        {
            switch (mode)
            {
                case "animation":
                    clock.Apply(s, screen, true);
                    Pump(240);
                    clock.FadeAway(() => clock.Apply(s, screen));
                    Pump(170);
                    if (clock.Summoned) throw new Exception("Stuck animation");
                    break;
                case "watch":
                    File.WriteAllText(feed, i.ToString());
                    sources!.Configure([live]);
                    for (int wait = 0; wait < 100 && live.Text != i.ToString(); wait++) Pump(10);
                    if (live.Text != i.ToString()) throw new Exception("Missed widget load");
                    sources.Configure(null);
                    break;
                case "tasks":
                    clock.Apply(s,null);
                    clock.Apply(s,screen);
                    break;
                case "multi":
                    clock.Apply(s, portrait);
                    clock.Refresh();
                    clock.Apply(s, null);
                    clock.Apply(s, screen);
                    break;
                case "cycle":
                    clock.Apply(alternate, other);
                    clock.Apply(alternate, null);
                    clock.Apply(s, screen);
                    break;
                case "summon":
                    clock.Apply(s, screen, true);
                    clock.Apply(s, screen);
                    break;
                case "widgets":
                    foreach (var w in s.Widgets) w.Template = "CPU " + i;
                    break;
                case "settings":
                    using (var dialog = context.CreateSettings())
                    {
                        dialog.StartPosition = FormStartPosition.Manual;
                        dialog.Location = new(-20000, -20000);
                        dialog.Show();
                        dialog.Refresh();
                        dialog.Close();
                    }
                    break;
                case "editors":
                    using (var layout = new PlacementForm(s, size, _ => {}))
                    using (var style = new TileStyleEditor(s.TileAppearance, s.SummonAnimation))
                    using (var widget = new WidgetEditor(new Widget(), s))
                    {
                        foreach (var editor in new Form[] { layout, style, widget })
                        {
                            editor.StartPosition = FormStartPosition.Manual;
                            editor.Location = new(-20000, -20000);
                            editor.Show();
                            editor.Refresh();
                            editor.Close();
                        }
                    }
                    break;
            }
            if (compact)
                clock.Band.Render(renderer, size, ClockBand.Bounds(size, s), s, date.AddSeconds(i).AddMilliseconds(75));
            else if (render)
            {
                renderer.Draw(canvas!, size, s, date.AddSeconds(i).AddMilliseconds(75));
                tiles.Draw(canvas!, renderer);
                canvas!.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            }
            else if (mode == "alpha4k") clock.RefreshTime();
            else clock.Refresh();
        }

        for (int i = 0; i < batch; i++) Step(i);
        Application.DoEvents();
        bool collect = !args.Contains("--natural");
        Sample("warm", 0, collect);
        for (int round = 1; round <= rounds; round++)
        {
            for (int i = 0; i < batch; i++) Step(round * batch + i);
            Application.DoEvents();
            Sample("load", round * batch);
            if (collect) Sample("retained", round * batch, true);
        }
        tiles.Clear();
        if (mode == "watch") File.Delete(feed);
        renderer.Clear();
        canvas?.Dispose();
        buffer?.Dispose();
        clock.Apply(s, null);
        Application.DoEvents();
        Sample("hidden", rounds * batch, true);
    }

    internal static void VerifyBand()
    {
        using var band = new ClockBand();
        using var full = new ClockRenderer();
        using var compact = new ClockRenderer();
        foreach (var size in new Size[] { new(651,377), new(360,640), new(1280,280), new(3840,2160) })
        {
            using var expected = new Bitmap(size.Width, size.Height);
            using var actual = new Bitmap(size.Width, size.Height);
            using var g = Graphics.FromImage(expected);
            using var h = Graphics.FromImage(actual);
            var led = Basic() with { Style = ClockStyle.SevenSegment, Glow = 27, SegmentBackgroundGlow = 9,
                Wear = 34, InsideWear = 30, FadeInMs = 39, FadeOutMs = 255 };
            foreach (var s in new ClockSettings[] {
                led, led with { Shift = true, Size = 100, Glow = 100, SegmentBackgroundGlow = 100, Seconds = false },
                Basic(), Basic() with { Shift = true, Use24Hour = false, Size = 100 },
                Basic() with { Style = ClockStyle.ThinMinimal, Seconds = false, Background = "#19394A" },
                Basic() with { Size = 10, GlobalScale = 1, Seconds = false, Shift = true } })
            {
                if (!ClockBand.Supports(s)) throw new Exception("Invalid compact fixture");
                var time = new DateTime(2026,1,1,23,59,48);
                full.Draw(g, size, s, time);
                band.Paint(h, compact, size, s, time);
                g.Flush(); h.Flush();
                var row = new int[size.Width];
                var other = new int[size.Width];
                var rect = new Rectangle(Point.Empty, size);
                var a = expected.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly, expected.PixelFormat);
                var b = actual.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly, actual.PixelFormat);
                var bounds = ClockBand.Bounds(size, s);
                int differences = 0, max = 0;
                try
                {
                    for (int y = 0; y < size.Height; y++)
                    {
                        Marshal.Copy(a.Scan0 + y * a.Stride, row, 0, size.Width);
                        Marshal.Copy(b.Scan0 + y * b.Stride, other, 0, size.Width);
                        if (row.AsSpan().SequenceEqual(other)) continue;
                        for (int x = 0; x < row.Length; x++)
                        {
                            if (row[x] == other[x]) continue;
                            if (!bounds.Contains(x, y)) throw new Exception($"Clipping {s.Style} at {size} ({x},{y})");
                            differences++;
                            for (int bit = 0; bit < 32; bit += 8)
                                max = Math.Max(max, Math.Abs(((row[x] >> bit) & 255) - ((other[x] >> bit) & 255)));
                        }
                    }
                }
                finally { expected.UnlockBits(a); actual.UnlockBits(b); }
                // GDI+ rounds fractional paths differently after translation. Limit both
                // the affected area and the largest per-channel change.
                int tolerance = s.Style switch { ClockStyle.ThinMinimal => 12, ClockStyle.SevenSegment => 3, _ => 0 };
                int divisor = s.Style == ClockStyle.SevenSegment ? 2000 : 100000;
                if (max > tolerance || differences > size.Width * size.Height / divisor) throw new Exception($"{size} {s.Style} diff={differences} max={max}");
            }
        }
        Console.WriteLine("Passed compact clock pixel comparisons");
    }
}
