using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopClock;

[JsonConverter(typeof(JsonStringEnumConverter<ClockStyle>))]
enum ClockStyle { ModernMinimal, SevenSegment, RetroFlip, ThinMinimal }

sealed record ClockSettings
{
    public bool Enabled { get; set; } = true;
    public string? Display { get; set; }
    public ClockStyle Style { get; set; } = ClockStyle.SevenSegment;
    public string Foreground { get; set; } = "#D90005";
    public string Background { get; set; } = "#000000";
    public int BackgroundOpacity { get; set; } = 100;
    public string? SegmentColor { get; set; }
    public string? FlipCardColor { get; set; }
    public int Brightness { get; set; } = 88;
    public int Glow { get; set; } = 27;
    public int FadeInMs { get; set; } = 39;
    public int FadeOutMs { get; set; } = 255;
    public int Flicker { get; set; }
    public int Wear { get; set; } = 34;
    public int InsideWear { get; set; } = 30;
    public string? DateFont { get; set; }
    public string? DateColor { get; set; }
    public int DateGlow { get; set; }
    public int DateSize { get; set; } = 100;
    public int DateGap { get; set; } = 12;
    public int GlobalScale { get; set; } = 100;
    public bool SnapToGrid { get; set; }
    public int GridSize { get; set; } = 10;
    public Dictionary<string, Placement> Placements { get; set; } = new();
    public List<TaskPanel> TaskPanels { get; set; } = [];
    public List<Widget> Widgets { get; set; } = [];
    public bool AgeDate { get; set; }
    public int FlipSpeed { get; set; }
    public int SegmentBackgroundGlow { get; set; } = 9;
    public int SegmentCornerSharpness { get; set; } = 19;
    public int FlipBackgroundGlow { get; set; }
    public int SegmentTransparency { get; set; } = 91;
    public int FlipTransparency { get; set; } = 86;
    public int Size { get; set; } = 64;
    public bool Seconds { get; set; } = true;
    public bool Date { get; set; }
    public bool Weekday { get; set; }
    public bool Use24Hour { get; set; } = true;
    public bool TopMost { get; set; }
    public bool Shift { get; set; }
    public bool Startup { get; set; }
    public bool Hotkey { get; set; }
    public Keys VisibilityKey { get; set; } = DashboardKey.Default;
    public bool Dashboard { get; set; }
    public Keys SummonKey { get; set; } = DashboardKey.Default;
    public int SummonOpacity { get; set; } = 75;
    public bool TilesOnSummonOnly { get; set; }
    public List<ShortcutTile> Shortcuts { get; set; } = [];
    public TileStyle TileAppearance { get; set; } = new();
    public SummonMotion SummonAnimation { get; set; } = new();
}

static class SettingsService
{
    internal static readonly string Folder = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "DesktopClock");

    internal static string PathFor(string id, string? folder = null)
    {
        if (!ClockInstances.Valid(id)) throw new ArgumentException("Invalid clock instance ID.", nameof(id));
        return Path.Combine(folder ?? Folder, id == ClockInstances.Default ? "settings.json" : $"settings.{id}.json");
    }

    public static IEnumerable<string> Profiles(string? folder = null)
    {
        folder ??= Folder;
        if (!Directory.Exists(folder)) return [ClockInstances.Default];
        return Directory.EnumerateFiles(folder, "settings.*.json")
            .Select(path => Path.GetFileName(path)["settings.".Length..^".json".Length])
            .Where(id => id != ClockInstances.Default && ClockInstances.Valid(id))
            .Prepend(ClockInstances.Default).ToArray();
    }

    public static ClockSettings Load(string id = ClockInstances.Default)
    {
        try
        {
            return Parse(File.ReadAllText(PathFor(id)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public static ClockSettings Parse(string json)
    {
        var s = JsonSerializer.Deserialize<ClockSettings>(json) ?? new();
        s.Size = Math.Clamp(s.Size, 10, 100);
        s.GlobalScale = Math.Clamp(s.GlobalScale, 1, 1000);
        s.GridSize = Math.Clamp(s.GridSize, 1, 100);
        s.DateSize = Math.Clamp(s.DateSize, 1, 400);
        s.DateGap = Math.Clamp(s.DateGap, 0, 200);
        s.DateGlow = Math.Clamp(s.DateGlow, 0, 100);
        if (!Valid(s.DateColor)) s.DateColor = null;
        s.Widgets = (s.Widgets ?? []).OfType<Widget>().DistinctBy(w => w.Id).ToList();
        foreach (var widget in s.Widgets) widget.Normalize();
        s.TileAppearance = (s.TileAppearance ?? new()).Normalize();
        s.SummonAnimation = (s.SummonAnimation ?? new()).Normalize();
        var ids = new HashSet<Guid>();
        s.Shortcuts = (s.Shortcuts ?? []).OfType<ShortcutTile>()
            .Where(t => !string.IsNullOrWhiteSpace(t.Name) && ShortcutTile.Valid(t.Target))
            .Select(t => t with { Id = t.Id != Guid.Empty && ids.Add(t.Id) ? t.Id : Guid.NewGuid(),
                Appearance = t.Appearance?.Normalize() }).ToList();
        s.TaskPanels = (s.TaskPanels ?? []).OfType<TaskPanel>().DistinctBy(p => p.Id).ToList();
        foreach (var panel in s.TaskPanels) panel.Normalize();
        var keys = Placement.Names.Concat(s.TaskPanels.Select(p => p.Key)).Concat(s.Widgets.Select(w => w.Key))
            .Concat(s.Shortcuts.Select(t => t.Key)).Append(ShortcutTile.AddKey).ToHashSet();
        s.Placements = (s.Placements ?? new()).Where(pair => keys.Contains(pair.Key)
            && pair.Value is { Valid: true }).ToDictionary();
        s.Brightness = Math.Clamp(s.Brightness, 1, 100);
        s.BackgroundOpacity = Math.Clamp(s.BackgroundOpacity, 0, 100);
        s.SummonOpacity = Math.Clamp(s.SummonOpacity, 1, 100);
        if (!DashboardKey.Valid(s.SummonKey)) s.SummonKey = DashboardKey.Default;
        if (!DashboardKey.Valid(s.VisibilityKey)) s.VisibilityKey = DashboardKey.Default;
        s.Glow = Math.Clamp(s.Glow, 0, 100);
        s.FadeInMs = Math.Clamp(s.FadeInMs, 0, 800);
        s.FadeOutMs = Math.Clamp(s.FadeOutMs, 0, 800);
        s.Flicker = Math.Clamp(s.Flicker, 0, 100);
        s.Wear = Math.Clamp(s.Wear, 0, 100);
        s.InsideWear = Math.Clamp(s.InsideWear, 0, 100);
        if (string.IsNullOrWhiteSpace(s.DateFont) || s.DateFont.Length > 128) s.DateFont = null;
        s.FlipSpeed = Math.Clamp(s.FlipSpeed, 0, 100);
        s.SegmentBackgroundGlow = Math.Clamp(s.SegmentBackgroundGlow, 0, 100);
        s.SegmentCornerSharpness = Math.Clamp(s.SegmentCornerSharpness, 0, 100);
        s.FlipBackgroundGlow = Math.Clamp(s.FlipBackgroundGlow, 0, 100);
        s.SegmentTransparency = Math.Clamp(s.SegmentTransparency, 0, 100);
        s.FlipTransparency = Math.Clamp(s.FlipTransparency, 0, 100);
        if (!Enum.IsDefined(s.Style)) s.Style = ClockStyle.ModernMinimal;
        if (!Valid(s.Foreground)) s.Foreground = "#FFFFFF";
        if (!Valid(s.Background)) s.Background = "#000000";
        if (!Valid(s.SegmentColor)) s.SegmentColor = null;
        if (!Valid(s.FlipCardColor)) s.FlipCardColor = null;
        return s;

        static bool Valid(string? color) => color is { Length: 7 } &&
            color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit);
    }

    public static void Save(ClockSettings settings, string id = ClockInstances.Default)
    {
        Directory.CreateDirectory(Folder);
        string file = PathFor(id);
        string temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, file, true);
    }
}
