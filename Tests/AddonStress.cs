using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text;
using DesktopClock;

static partial class Tests
{
    sealed record AddonFixture(string File, string Template, string Expected,
        WidgetKind Kind = WidgetKind.Auto, string Delimiter = ",", int Row = -1);

    static void TestAddonZoo()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "DesktopClock.csproj")))
        {
            root = Directory.GetParent(root)?.FullName ?? throw new DirectoryNotFoundException(
                "Could not locate the DesktopClock project root.");
        }
        string examples = Path.Combine(root, "Examples", "AddonZoo");
        string work = Path.Combine(AppContext.BaseDirectory, "addon-zoo-stress");
        Directory.CreateDirectory(work);

        var fixtures = new AddonFixture[]
        {
            new("weather.json", "{weather.city}: {weather.temperature:0} °C · {weather.condition}", "Riverton: 18 °C · Clear"),
            new("system.json", "CPU {cpu.usage:0}% · RAM {memory.usedMiB:0} MiB", "CPU 37% · RAM 6144 MiB"),
            new("graphics.json", "{cards.0.name} {cards.0.load:0}% · {cards.0.temperature:0} °C", "Arc 63% · 54 °C"),
            new("music.json", "{player.artist} — {player.track} ({player.state})", "The Example Band — Quiet Signals (Playing)"),
            new("build.json", "{job.name}: {job.state} · {job.percent:0}%", "DesktopClock: Succeeded · 100%"),
            new("schedule.json", "Next: {events.0.title} at {events.0.time}", "Next: Design review at 14:30"),
            new("focus.json", "{timer.label}: {timer.remaining} · {timer.mode}", "Writing: 18:42 · Focus"),
            new("workers.json", "Queue {queue.waiting:0} · {queue.active:0} active · {items.0.name}", "Queue 7 · 3 active · Preview"),
            new("network.json", "{interface.name}: {interface.rxMiB:0} MiB down · online {peers.0.online}", "Ethernet: 824 MiB down · online True"),
            new("alerts.json", "{alerts.open:0} alerts · {alerts.latest}", "2 alerts · Disk usage above 80%"),
            new("projects.csv", "{name} · {state} · {progress:0}%", "Clock · Running · 72%", Kind: WidgetKind.Csv, Row: 1),
            new("markets.csv", "{ticker} {price:0.00} ({change:0.00})", $"BETA {98.76.ToString("0.00", System.Globalization.CultureInfo.CurrentCulture)} ({(-0.42).ToString("0.00", System.Globalization.CultureInfo.CurrentCulture)})", Kind: WidgetKind.Csv, Row: 2),
            new("tasks.csv", "{title} · done: {done}", "Fix, test · done: false", Kind: WidgetKind.Csv, Row: 1),
            new("expenses.csv", "{category}: {amount:0.00} {currency}", $"Travel: {84.50.ToString("0.00", System.Globalization.CultureInfo.CurrentCulture)} USD", Kind: WidgetKind.Csv, Delimiter: ";", Row: 1),
            new("inventory.csv", "{item} · {available:0} available", "Adapters · 18 available", Kind: WidgetKind.Csv, Delimiter: "|", Row: 1),
            new("sensors.tsv", "{sensor} {reading:0} {unit}", "Room 22 °C", Kind: WidgetKind.Csv, Delimiter: "\t", Row: 1),
            new("statuses.psv", "{service} · {state}", "Search · Healthy", Kind: WidgetKind.Csv, Delimiter: "|", Row: 1),
            new("headlines.txt", "News: {value}", "News: All systems nominal", Kind: WidgetKind.Text, Row: -1),
            new("build-log.txt", "Build: {value}", "Build: Compiling widgets", Kind: WidgetKind.Text, Row: 2),
            new("now-playing.txt", "{value}", "Björk — Jóga", Kind: WidgetKind.Text, Row: 1),
            new("multiline.txt", "{value}", "Line one\nLine two\nLine three", Kind: WidgetKind.Text, Row: 0)
        };

        var widgets = new List<Widget>();
        foreach (var fixture in fixtures)
        {
            string source = Path.Combine(examples, fixture.File);
            Check(File.Exists(source), $"Addon fixture exists: {fixture.File}");
            string destination = Path.Combine(work, fixture.File);
            File.Copy(source, destination, true);
            var widget = new Widget
            {
                Name = Path.GetFileNameWithoutExtension(fixture.File),
                File = destination,
                Kind = fixture.Kind,
                Delimiter = fixture.Delimiter,
                Row = fixture.Row,
                Template = fixture.Template
            };
            string actual = WidgetData.Parse(WidgetData.Read(destination), [widget]).Single().ValueOrThrow();
            Check(actual.ReplaceLineEndings("\n") == fixture.Expected.ReplaceLineEndings("\n"),
                $"Addon template: {fixture.File} ({actual})");
            widgets.Add(widget);
        }

        for (int i = 0; i < 43; i++)
        {
            var fixture = fixtures[i % fixtures.Length];
            widgets.Add(new Widget
            {
                Name = $"Shared feed {i + 1}",
                File = Path.Combine(work, fixture.File),
                Kind = fixture.Kind,
                Delimiter = fixture.Delimiter,
                Row = fixture.Row,
                Template = fixture.Template
            });
        }

        using var owner = new Control();
        _ = owner.Handle;
        using var sources = new WidgetSources(owner, _ => { });
        var readTimer = Stopwatch.StartNew();
        sources.Configure(widgets);
        WaitFor(() => widgets.All(w => w.Error == null && w.Updated != null), "Load 64 widgets from 21 shared local feeds");
        readTimer.Stop();

        string burstPath = Path.Combine(work, "weather.json");
        var burstWidget = new Widget { File = burstPath, Kind = WidgetKind.Json, Template = "{sequence:0}", Row = 0 };
        File.WriteAllText(burstPath, """{"sequence":0}""");
        sources.Configure([burstWidget]);
        WaitFor(() => burstWidget.Updated != null, "Load feed before replacement burst");
        var burstTimer = Stopwatch.StartNew();
        const int replacements = 100;
        for (int i = 1; i <= replacements; i++)
        {
            string temporary = burstPath + ".tmp";
            File.WriteAllText(temporary, $$"""{"sequence":{{i}}}""");
            File.Move(temporary, burstPath, true);
        }
        WaitFor(() => burstWidget.Text == replacements.ToString(), "Recover latest value after atomic replacement burst");
        burstTimer.Stop();

        const int distinctFeeds = 128;
        var manyFeedWidgets = Enumerable.Range(0, distinctFeeds).Select(i =>
        {
            string path = Path.Combine(work, $"feed-{i:000}.json");
            File.WriteAllText(path, $$"""{"sequence":{{i}}}""");
            return new Widget { File = path, Kind = WidgetKind.Json, Template = "{sequence:0}" };
        }).ToList();
        var manyFeedTimer = Stopwatch.StartNew();
        sources.Configure(manyFeedWidgets);
        WaitFor(() => manyFeedWidgets.All(w => w.Error == null && w.Updated != null), "Load 128 distinct watched feeds");
        manyFeedTimer.Stop();
        var updateTimer = Stopwatch.StartNew();
        for (int i = 0; i < distinctFeeds; i++)
        {
            string path = manyFeedWidgets[i].File;
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, $$"""{"sequence":{{i + distinctFeeds}}}""");
            File.Move(temporary, path, true);
        }
        WaitFor(() =>
        {
            for (int i = 0; i < manyFeedWidgets.Count; i++)
                if (manyFeedWidgets[i].Text != (i + distinctFeeds).ToString()) return false;
            return true;
        }, "Reload 128 feeds after a simultaneous update burst");
        updateTimer.Stop();

        static string Error(string raw, Widget widget) =>
            WidgetData.Parse(raw, [widget]).Single().Error ?? "";
        var edge = new Widget { Kind = WidgetKind.Json, Template = "{missing}" };
        Check(Error("{}", edge).Contains("Missing JSON field", StringComparison.Ordinal), "Missing JSON field reports an error");
        Check(Error("""{"value":"x"}""", edge with { Template = "{value:0;}" }).Contains("numeric formats", StringComparison.Ordinal),
            "Invalid numeric format reports an error");
        Check(Error(new string('x', 4097), new Widget { Kind = WidgetKind.Text, Template = "{value}" })
            .Contains("4096", StringComparison.Ordinal), "Rendered text limit is enforced");
        Check(WidgetData.Parse(new string('x', 4096), [new Widget { Kind = WidgetKind.Text, Template = "{value}" }])
            .Single().Value?.Length == 4096, "Rendered text at limit is accepted");

        string oversized = Path.Combine(work, "oversized.json");
        File.WriteAllBytes(oversized, new byte[1024 * 1024 + 1]);
        bool oversizedRejected = false;
        try { _ = WidgetData.Read(oversized); }
        catch (FormatException e) when (e.Message.Contains("1 MiB", StringComparison.Ordinal)) { oversizedRejected = true; }
        Check(oversizedRejected, "Input over 1 MiB is rejected before parsing");

        string invalidUtf8 = Path.Combine(work, "invalid-utf8.txt");
        File.WriteAllBytes(invalidUtf8, [0xFF, 0xFA]);
        bool utf8Rejected = false;
        try { _ = WidgetData.Read(invalidUtf8); }
        catch (System.Text.DecoderFallbackException) { utf8Rejected = true; }
        Check(utf8Rejected, "Invalid UTF-8 is rejected");

        string rowFlood = Path.Combine(work, "row-flood.csv");
        using (var writer = new StreamWriter(rowFlood, false, new UTF8Encoding(false)))
        {
            writer.WriteLine("name,value");
            for (int i = 0; i < 100_002; i++) writer.WriteLine("a,b");
        }
        var rowAllocBefore = GC.GetTotalAllocatedBytes(false);
        var rowTimer = Stopwatch.StartNew();
        string rowError = Error(WidgetData.Read(rowFlood), new Widget { Kind = WidgetKind.Csv, Template = "{name}" });
        rowTimer.Stop();
        long rowAllocated = GC.GetTotalAllocatedBytes(false) - rowAllocBefore;
        long rowBytes = new FileInfo(rowFlood).Length;
        Check(rowError.Contains("Too many CSV rows", StringComparison.Ordinal), "CSV row-count limit rejects a row flood");
        Check(rowBytes < 1024 * 1024, "CSV row flood stays within the input byte limit");

        var loadWidgets = Enumerable.Range(0, 1024).Select(i => new Widget
        {
            Name = $"Feed {i:0000}",
            File = Path.Combine(work, "system.json"),
            Kind = WidgetKind.Json,
            Template = $"CPU {i:0000} {{cpu.usage:0}}%"
        }).ToList();
        var feedTimer = Stopwatch.StartNew();
        sources.Configure(loadWidgets);
        WaitFor(() => loadWidgets.All(w => w.Error == null && w.Updated != null), "Load 1024 widgets sharing one live JSON feed");
        feedTimer.Stop();

        var renderWidgets = Enumerable.Range(0, 1024).Select(i => new Widget
        {
            Name = $"Stress {i:000}",
            Template = $"Widget {i:000}",
            Kind = WidgetKind.Text,
            LastGood = loadWidgets[i].Text + $"  CPU 52.3%  Memory 6144 MiB  {new string((char)('A' + i % 26), 48)}",
            Glow = 0,
            Size = 12
        }).ToList();
        var renderSettings = new ClockSettings { Widgets = renderWidgets };
        var renderProcess = Process.GetCurrentProcess();
        renderProcess.Refresh();
        using var bitmap = new Bitmap(1920, 1080, PixelFormat.Format32bppPArgb);
        using var canvas = Graphics.FromImage(bitmap);
        int gdiBefore = GetGuiResources(renderProcess.Handle, 0);
        long memoryBefore = GC.GetTotalAllocatedBytes(false);
        var coldTimer = Stopwatch.StartNew();
        using (var renderer = new ClockRenderer())
        {
            renderer.Draw(canvas, bitmap.Size, renderSettings, new DateTime(2026, 12, 26, 12, 30, 0));
            canvas.Flush();
            coldTimer.Stop();
            var renderTimer = Stopwatch.StartNew();
            for (int i = 1; i <= 12; i++)
            {
                renderer.Draw(canvas, bitmap.Size, renderSettings, new DateTime(2026, 12, 26, 12, 30, 0).AddMilliseconds(i * 100));
                canvas.Flush();
            }
            renderTimer.Stop();
            Console.WriteLine($"CSV row flood ({rowBytes / 1024} KiB): {rowTimer.ElapsedMilliseconds} ms; " +
                $"{rowAllocated / 1024} KiB allocated. 1024 widgets: feed load {feedTimer.ElapsedMilliseconds} ms; " +
                $"first render {coldTimer.ElapsedMilliseconds} ms; 12 warm frames {renderTimer.ElapsedMilliseconds} ms.");
        }
        long allocated = GC.GetTotalAllocatedBytes(false) - memoryBefore;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        int gdiDelta = GetGuiResources(renderProcess.Handle, 0) - gdiBefore;
        Check(gdiDelta < 10, $"1024-widget GDI resource delta {gdiDelta}");

        var shortcuts = Enumerable.Range(0, 128)
            .Select(i => new ShortcutTile($"Tool {i:000}", $"https://example.org/tool/{i}")).ToList();
        var placements = new Dictionary<string, Placement>();
        for (int i = 0; i < shortcuts.Count; i++)
        {
            float left = i % 16 * 22;
            float top = i / 16 * 22;
            placements[shortcuts[i].Key] = new(left, top, left + 20, top + 20);
        }
        var tileSettings = new ClockSettings
        {
            Dashboard = true,
            Size = 100,
            Shortcuts = shortcuts,
            Placements = placements,
            TileAppearance = new TileStyle { Glow = 18, Shadow = 15 }
        };
        var tileStrip = new TileStrip();
        tileStrip.Arrange(tileSettings, true, bitmap.Size, 96, 0);
        Check(tileStrip.Count == shortcuts.Count + 1, "Arrange 128 custom shortcut tiles");
        int tileGdiBefore = GetGuiResources(renderProcess.Handle, 0);
        var tileTimer = Stopwatch.StartNew();
        using (var renderer = new ClockRenderer())
        {
            for (int i = 0; i < 12; i++)
            {
                renderer.Draw(canvas, bitmap.Size, tileSettings, DateTime.Now);
                tileStrip.Draw(canvas, renderer);
                canvas.Flush();
            }
        }
        tileTimer.Stop();
        tileStrip.Clear();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        int tileGdiDelta = GetGuiResources(renderProcess.Handle, 0) - tileGdiBefore;
        Check(tileGdiDelta < 10, $"128-tile GDI resource delta {tileGdiDelta}");

        Console.WriteLine($"Addon zoo: {fixtures.Length} feed examples; {widgets.Count} live widgets loaded in {readTimer.ElapsedMilliseconds} ms; " +
            $"{replacements} atomic updates recovered in {burstTimer.ElapsedMilliseconds} ms.");
        Console.WriteLine($"{distinctFeeds} distinct watched feeds loaded in {manyFeedTimer.ElapsedMilliseconds} ms and " +
            $"reloaded in {updateTimer.ElapsedMilliseconds} ms after an atomic update burst.");
        Console.WriteLine($"Render stress: 1024 widgets × 13 frames allocated {allocated / 1024} KiB; GDI handle delta {gdiDelta}.");
        Console.WriteLine($"Dashboard stress: {shortcuts.Count} custom URL tiles rendered × 12 frames in {tileTimer.ElapsedMilliseconds} ms; " +
            $"GDI handle delta {tileGdiDelta}; launch targets were not invoked.");
        Console.WriteLine("Addon boundary checks passed: malformed fields/formats, 4096-char output, >1 MiB input, invalid UTF-8 and 100k-row CSV.");
    }
}
