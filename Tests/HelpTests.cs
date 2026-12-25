using DesktopClock;
using System.Text.Json;

static partial class Tests
{
    static void CheckHelp(Form form, string expected)
    {
        var help = form.Controls.OfType<Button>().Single(b => b.Text == "Help   F1");
        Check(help.Visible && form.ClientRectangle.Contains(help.Bounds), "Help button visible on " + expected);
        help.PerformClick();
        Application.DoEvents();
        var manual = form.OwnedForms.OfType<ManualForm>().Single();
        Check(manual.Visible && manual.Current?.Title == expected, "Context help for " + expected);
        manual.Close();
        form.Activate();
        typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(form, [new KeyEventArgs(Keys.F1)]);
        var shortcut = form.OwnedForms.OfType<ManualForm>().Single();
        Check(shortcut.Current?.Title == expected, "F1 shortcut for " + expected);
        shortcut.Close();
        form.Activate();
    }

    static void TestHelp(Action<Form,string> capture)
    {
        var topics = ClockHelp.Topics;
        Check(topics.Length >= 25 && topics.DistinctBy(t => t.Title).Count() == topics.Length, "Help contents");
        foreach (var key in Placement.Names) Check(ClockHelp.Guide.Contains(key), "Key " + key);
        foreach (var json in new[] { JsonSerializer.Serialize(new ClockSettings()), JsonSerializer.Serialize(new Widget()) })
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var property in doc.RootElement.EnumerateObject())
                Check(ClockHelp.Guide.Contains(property.Name), "Document " + property.Name);
        }
        var snippets = ClockHelp.Guide.Split("\n\n").Where(b => b.StartsWith("    {")).ToList();
        foreach (var snippet in snippets) JsonDocument.Parse(snippet).Dispose();
        var widget = snippets.Single(s => s.Contains("CPU temperature"));
        var boxes = snippets.Single(s => s.Contains("widget:c0a"));
        var loaded = SettingsService.Parse("{\"Widgets\":[" + widget + "],\"Placements\":" + boxes + "}");
        Check(loaded.Placements.ContainsKey(loaded.Widgets[0].Key), "AI example placement survives parsing");
        Check(WidgetData.Parse(snippets.Single(s => s.Contains("\"temperature\"")), loaded.Widgets)[0].ValueOrThrow().StartsWith("CPU 52"),
            "AI widget template");
        using var form = new ManualForm();
        form.Show();
        foreach (var topic in topics)
        {
            form.Navigate(topic);
            form.Refresh();
            if (topic.Title == "Layout editor") capture(form, "help-layout");
            if (topic.Title == "AI assistant guide") capture(form, "help-ai");
        }
        var tabs = form.Controls.OfType<TabControl>().Single();
        tabs.SelectedIndex = 1;
        tabs.SelectedTab!.Controls.OfType<ListBox>().Single().SelectedItem = "Flicker";
        Check(form.Current?.Title == "Seven Segment LED", "Keyword index");
        tabs.SelectedIndex = 2;
        var search = tabs.SelectedTab!.Controls.OfType<TextBox>().Single();
        search.Text = "CSV delimiter";
        var results = tabs.SelectedTab.Controls.OfType<ListBox>().Single();
        Check(results.Items.Cast<ClockHelp.Topic>().Any(t => t.Title == "CSV and TSV tables"), "Full-text search");
        results.SelectedItem = topics.Single(t => t.Title == "CSV and TSV tables");
        var prior = form.Current;
        form.Controls.OfType<Button>().Single(b => b.Text == "Home").PerformClick();
        form.Controls.OfType<Button>().Single(b => b.Text.Contains("Back")).PerformClick();
        Check(form.Current == prior, "History back");
        form.Close();
        Console.WriteLine($"Passed {topics.Length} Help topics and {snippets.Count} AI examples");
    }
}
