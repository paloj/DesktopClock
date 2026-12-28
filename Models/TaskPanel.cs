using System.ComponentModel;
using System.Text.Json.Serialization;

namespace DesktopClock;

[JsonConverter(typeof(JsonStringEnumConverter<TaskLayout>))]
enum TaskLayout { List, Grid, HorizontalDock, VerticalDock, Text }
[JsonConverter(typeof(JsonStringEnumConverter<TaskOrder>))]
enum TaskOrder { Activation, Title, Application }
[JsonConverter(typeof(JsonStringEnumConverter<TaskScreens>))]
enum TaskScreens { All, ThisClock, Selected }

sealed record TaskPanel
{
    [Browsable(false)] public Guid Id { get; set; } = Guid.NewGuid();
    internal string Key => "tasks:" + Id.ToString("N");
    public string Title { get; set; } = "Running apps";
    public bool Enabled { get; set; } = true;
    public bool ShowCount { get; set; } = true;
    public TaskLayout Layout { get; set; }
    public TaskOrder Sort { get; set; }
    public bool GroupByApplication { get; set; }
    [Category("Actions")] public bool ClickActiveToMinimize { get; set; }
    [Category("Actions")] public bool MiddleClickClose { get; set; }
    [Category("Filter")] public bool IncludeMinimized { get; set; } = true;
    [Category("Filter")] public bool CurrentDesktopOnly { get; set; } = true;
    [Category("Filter")] public TaskScreens Monitors { get; set; }
    [Category("Filter"), Description("Comma-separated Windows display numbers, e.g. 1,3")]
    public string Displays { get; set; } = "";
    [Category("Filter"), Description("Comma-separated process names, e.g. brave,steam. Empty includes all.")]
    public string Include { get; set; } = "";
    [Category("Filter")] public string Exclude { get; set; } = "";
    [Category("Layout")] public int Rows { get; set; } = 8;
    [Category("Layout")] public int Columns { get; set; } = 3;
    [Category("Layout")] public int Padding { get; set; } = 8;
    [Category("Layout")] public int Gap { get; set; } = 4;
    [Category("Layout")] public int IconSize { get; set; } = 22;
    [Category("Layout")] public StringAlignment Alignment { get; set; }
    [Category("Appearance")] public string Font { get; set; } = "Segoe UI";
    [Category("Appearance")] public int FontSize { get; set; } = 14;
    [Category("Appearance")] public int Glow { get; set; }
    [Category("Appearance")] public int Opacity { get; set; } = 88;
    [Category("Appearance")] public int Radius { get; set; } = 10;
    [Category("Appearance")] public int BorderWidth { get; set; } = 1;
    [Category("Colors")] public string Background { get; set; } = "#111923";
    [Category("Colors")] public string Border { get; set; } = "#496079";
    [Category("Colors")] public string Text { get; set; } = "#FFFFFF";
    [Category("Colors")] public string Active { get; set; } = "#116A74";
    [Category("Colors")] public string Inactive { get; set; } = "#243143";
    [Category("Colors")] public string Minimized { get; set; } = "#161D28";
    [Category("Colors")] public string Hover { get; set; } = "#365981";

    internal void Normalize()
    {
        if (Id == Guid.Empty) Id = Guid.NewGuid();
        Title ??= ""; Font ??= "Segoe UI"; Include ??= ""; Exclude ??= ""; Displays ??= "";
        Rows = Math.Clamp(Rows,1,50); Columns = Math.Clamp(Columns,1,50);
        Padding = Math.Clamp(Padding,0,100); Gap = Math.Clamp(Gap,0,100);
        IconSize = Math.Clamp(IconSize,8,128); FontSize = Math.Clamp(FontSize,6,96);
        Glow = Math.Clamp(Glow,0,100); Opacity = Math.Clamp(Opacity,0,100);
        Radius = Math.Clamp(Radius,0,100); BorderWidth = Math.Clamp(BorderWidth,0,12);
        if (!Enum.IsDefined(Alignment)) Alignment = StringAlignment.Near;
    }

    internal IEnumerable<TaskWindow[]> Groups(IEnumerable<TaskWindow> windows, string current)
    {
        static HashSet<string> Names(string value) => value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? x[..^4] : x).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var allow = Names(Include); var deny = Names(Exclude); var screens = Names(Displays);
        var items = windows.Where(w => (IncludeMinimized || !w.Minimized) && (!CurrentDesktopOnly || w.Current)
            && (Monitors == TaskScreens.All || (Monitors == TaskScreens.ThisClock ? w.Screen == current : screens.Contains(w.Screen)))
            && (allow.Count == 0 || allow.Contains(w.App)) && !deny.Contains(w.App));
        items = Sort switch { TaskOrder.Title => items.OrderBy(w => w.Title), TaskOrder.Application => items.OrderBy(w => w.App), _ => items };
        return GroupByApplication ? items.GroupBy(w => w.App, StringComparer.OrdinalIgnoreCase).Select(g => g.ToArray()) : items.Select(w => new[] { w });
    }
}
