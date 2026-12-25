namespace DesktopClock;

static class DashboardKey
{
    public const Keys Default = Keys.Control | Keys.Alt | Keys.K;
    public static bool Valid(Keys keys) =>
        (keys & Keys.Modifiers) is Keys.Control or Keys.Alt or (Keys.Control | Keys.Alt)
            or (Keys.Control | Keys.Shift) or (Keys.Alt | Keys.Shift) or (Keys.Control | Keys.Alt | Keys.Shift)
        && (keys & Keys.KeyCode) is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9 or >= Keys.F1 and <= Keys.F11
        && keys != (Keys.Alt | Keys.F4);
    public static string Label(Keys keys) => new KeysConverter().ConvertToString(keys) ?? "";
}

sealed record ShortcutTile(string Name, string Target)
{
    public Guid Id { get; init; } = Guid.NewGuid();
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => $"tile:{Id:N}";
    public TileStyle? Appearance { get; init; }
    public string? IconPath { get; init; }
    public const string AddKey = "tile:add";
    public static bool Web(string target) => Uri.TryCreate(target, UriKind.Absolute, out var url)
        && url.Scheme is "http" or "https" && url.Host.Length > 0;
    public static bool Valid(string? target) => !string.IsNullOrWhiteSpace(target)
        && !target.Any(char.IsControl) && (Path.IsPathFullyQualified(target) || Web(target));
    public static string SuggestedName(string target) => Web(target) ? new Uri(target).Host
        : Path.GetFileNameWithoutExtension(Path.TrimEndingDirectorySeparator(target));
}
