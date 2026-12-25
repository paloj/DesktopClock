using DesktopClock;
using System.Diagnostics;
using System.Text.Json;

static partial class Tests
{
    static void WaitFor(Func<bool> ready, string condition)
    {
        var time = Stopwatch.StartNew();
        while (!ready() && time.ElapsedMilliseconds < 4500)
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
        Check(ready(), condition);
    }

    static void TestWidgets(Action<Form,string> capture)
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "widget-samples");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "hardware.json");
        var cpu = new Widget { Kind = WidgetKind.Auto, File = file, Name = "CPU temperature",
            Template = "CPU  {cpu.temp:0} °C", Color = "#33DD99", MatchClock = false, Glow = 25 };
        var gpu = cpu with { Id = Guid.NewGuid(), Template = "GPU  {gpu.0:0} °C", Name = "GPU temperature" };
        var label = new Widget { Name = "Note", Template = "Hello {world}" };
        Check(WidgetData.Preview(label) == "Hello {world}", "Literal static text");
        var csv = new Widget { Kind = WidgetKind.Csv, Template = "{Name} {Price:0}" };
        Check(WidgetData.Parse("Name,Price\nA,11\n\"Test, Inc\",23.1", [csv]).Single().Value == "Test, Inc 23",
            "CSV quoted fields and last row");
        var text = new Widget { Kind = WidgetKind.Text, Template = "News • {value}", Row = 2 };
        Check(WidgetData.Parse("first\nsecond\nthird", [text]).Single().Value == "News • second", "TXT line");
        var options = new ClockSettings { Widgets = [cpu, gpu, label] };
        using var owner = new Control();
        _ = owner.Handle;
        int redraws = 0;
        using var service = new WidgetSources(owner, redraw => { if (redraw) redraws++; });
        File.WriteAllText(file, """{"cpu":{"temp":64.1},"gpu":[54]}""");
        Check(WidgetData.Fields(cpu).SequenceEqual(["cpu.temp", "gpu.0"]), "Discover nested JSON fields");
        service.Configure(options.Widgets);
        WaitFor(() => cpu.Text == "CPU  64 °C" && gpu.Text == "GPU  54 °C", "Load shared JSON");
        File.WriteAllText(file, "{");
        WaitFor(() => cpu.Error != null, "Report incomplete JSON");
        Check(cpu.Text == "CPU  64 °C" && redraws == 1, "Keep last valid values");
        File.WriteAllText(file + ".new", """{"cpu":{"temp":71},"gpu":[61]}""");
        File.Move(file + ".new", file, true);
        WaitFor(() => cpu.Error == null && cpu.Text == "CPU  71 °C" && gpu.Text == "GPU  61 °C", "Atomic replacement");
        var read = cpu.Updated;
        File.WriteAllText(file, """{"cpu":{"temp":71},"gpu":[61]}""");
        WaitFor(() => cpu.Updated > read, "Reload unchanged data");
        Check(redraws == 2, "Unchanged output does not redraw");
        service.Configure(null);
        File.WriteAllText(file, """{"cpu":{"temp":52},"gpu":[49]}""");
        service.Configure(options.Widgets);
        WaitFor(() => cpu.Text == "CPU  52 °C", "Reload after hidden");
        string missing = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".txt");
        var late = new Widget { File = missing, Kind = WidgetKind.Text, Template = "{value}" };
        service.Configure([cpu, gpu, late]);
        WaitFor(() => late.Error != null && late.Text == "N/A", "Missing file fallback");
        File.WriteAllText(missing, "ready");
        WaitFor(() => late.Text == "ready" && late.Error == null, "Created file recovery");
        using (var edit = new WidgetEditor(cpu, options))
        {
            edit.Show();
            WaitFor(() => edit.Controls.OfType<Label>().Any(l => l.Text.StartsWith("File loaded")), "Widget preview");
            capture(edit, "widget-editor");
            CheckHelp(edit, "Widget editor");
            edit.Close();
        }
        using (var layout = new PlacementForm(options, new Size(1920,1080), _ => {}))
        {
            layout.Show();
            Application.DoEvents();
            var parts = layout.Controls.OfType<ListBox>().Single();
            parts.SelectedItem = label.Key;
            var menu = parts.ContextMenuStrip!;
            var align = (ToolStripMenuItem)menu.Items[0];
            align.DropDownItems[5].PerformClick();
            align.DropDownItems[1].PerformClick();
            Check(layout.Draft.Placements.ContainsKey(label.Key), "Align widget");
            menu.Items[5].PerformClick();
            Check(layout.Draft.Widgets[0].Id == label.Id, "Widget ordering");
            capture(layout, "layout-widgets");
            CheckHelp(layout, "Layout editor");
            Check(parts.SelectedIndex >= 0, "Select static widget");
            Button Button(string name) => layout.Controls.OfType<Button>().Single(b => b.Text == name);
            Button("Duplicate").PerformClick();
            Check(layout.Draft.Widgets.Count == 4 && options.Widgets.Count == 3, "Duplicate in draft");
            Button("Undo").PerformClick();
            Check(layout.Draft.Widgets.Count == 3, "Undo duplicate");
            Button("Redo").PerformClick();
            Check(layout.Draft.Widgets.Count == 4, "Redo duplicate");
            var loaded = SettingsService.Parse(JsonSerializer.Serialize(layout.Draft));
            Check(loaded.Widgets.Count == 4 && loaded.Widgets[0].LastGood == null &&
                loaded.Placements.ContainsKey(loaded.Widgets[3].Key), "Persist widgets and placement only");
            layout.Close();
        }
        Console.WriteLine("Widget parsing, live reload, recovery, preview and layout passed");
    }

    static void TestManager(Form settings, Action<Form,string> capture)
    {
        using var timer = new System.Windows.Forms.Timer { Interval = 180 };
        int stage = 0;
        timer.Tick += (_, _) =>
        {
            var form = Application.OpenForms.Cast<Form>().Last();
            Button Button(string text) => form.Controls.OfType<Button>().Single(b => b.Text == text);
            switch (stage++)
            {
                case 0: Button("+ Static text").PerformClick(); break;
                case 1:
                    form.Controls.OfType<TextBox>().Single(t => t.AccessibleName == "Name").Text = "Welcome";
                    Button("Save widget").PerformClick();
                    break;
                case 2: Button("Duplicate").PerformClick(); break;
                case 3: Button("Disable").PerformClick(); break;
                default:
                    timer.Stop();
                    var list = form.Controls.OfType<ListView>().Single();
                    Check(list.Items.Count == 2 && list.Items[1].SubItems[2].Text == "Disabled", "Manager actions");
                    capture(form, "mod-manager");
                    CheckHelp(form, "Mod manager");
                    Button("Done").PerformClick();
                    break;
            }
        };
        timer.Start();
        settings.Controls.OfType<Button>().Single(b => b.Text == "Mods…").PerformClick();
        Check(stage == 5, "Manager completed");
    }
}
