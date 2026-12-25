namespace DesktopClock;

sealed record TileStyle
{
    public int Width { get; init; } = 98;
    public int Height { get; init; } = 98;
    public int Gap { get; init; } = 10;
    public int Bottom { get; init; } = 20;
    public int Radius { get; init; } = 14;
    public string Fill { get; init; } = "#151F2E";
    public int Opacity { get; init; } = 86;
    public string Border { get; init; } = "#92CFFF";
    public int BorderWidth { get; init; } = 1;
    public int BorderOpacity { get; init; } = 40;
    public string GlowColor { get; init; } = "#61BCFF";
    public int Glow { get; init; }
    public int Shadow { get; init; }
    public int IconSize { get; init; } = 42;
    public int IconOpacity { get; init; } = 100;
    public string LabelFont { get; init; } = "Segoe UI";
    public int LabelSize { get; init; } = 14;
    public string LabelColor { get; init; } = "#FFFFFF";
    public string LabelPosition { get; init; } = "Bottom";
    public int HoverGlow { get; init; } = 40;
    public int HoverLight { get; init; } = 22;
    public int HoverZoom { get; init; } = 4;
    public int PressDepth { get; init; } = 6;
    public int HoverMs { get; init; } = 100;

    public static readonly string[] Positions = ["Bottom", "Top", "Center", "Hidden"];
    public static readonly Dictionary<string, TileStyle> Presets = new()
    {
        ["Glass"] = new() { Opacity = 48, BorderOpacity = 58, Shadow = 25 },
        ["Minimal"] = new() { Opacity = 0, BorderWidth = 0, IconSize = 55 },
        ["OLED"] = new() { Fill = "#000000", Opacity = 100, BorderOpacity = 100, Glow = 65 },
        ["Industrial"] = new() { Radius = 0, Fill = "#303639", Border = "#EDAA50", BorderWidth = 3, Shadow = 60 },
        ["Retro LED"] = new() { Fill = "#220505", Border = "#FF4444", GlowColor = "#FF2828",
            LabelColor = "#FF7979", LabelFont = "Consolas", Glow = 55, Radius = 5 },
        ["Windows"] = new() { Fill = "#1759A2", Opacity = 95, Radius = 4, BorderWidth = 0, IconSize = 52 }
    };

    public TileStyle Normalize()
    {
        static int Percent(int v) => Math.Clamp(v, 0, 100);
        static string Color(string? hex, string fallback) => hex is { Length: 7 } && hex[0] == '#'
            && hex.Skip(1).All(Uri.IsHexDigit) ? hex : fallback;
        return this with
        {
            Width = Math.Clamp(Width, 16, 1024), Height = Math.Clamp(Height, 16, 1024),
            Gap = Math.Clamp(Gap, 0, 256), Bottom = Math.Clamp(Bottom, 0, 512),
            Radius = Math.Clamp(Radius, 0, 50), BorderWidth = Math.Clamp(BorderWidth, 0, 20),
            Fill = Color(Fill, "#151F2E"), Border = Color(Border, "#92CFFF"),
            GlowColor = Color(GlowColor, "#61BCFF"), LabelColor = Color(LabelColor, "#FFFFFF"),
            Opacity = Percent(Opacity), BorderOpacity = Percent(BorderOpacity), Glow = Percent(Glow), Shadow = Percent(Shadow),
            IconSize = Math.Clamp(IconSize, 1, 100), IconOpacity = Percent(IconOpacity),
            LabelFont = string.IsNullOrWhiteSpace(LabelFont) || LabelFont.Length > 128 ? "Segoe UI" : LabelFont,
            LabelSize = Math.Clamp(LabelSize, 6, 96), LabelPosition = Positions.Contains(LabelPosition) ? LabelPosition : "Bottom",
            HoverGlow = Percent(HoverGlow), HoverLight = Percent(HoverLight), HoverMs = Math.Clamp(HoverMs, 0, 1000),
            HoverZoom = Math.Clamp(HoverZoom, 0, 50), PressDepth = Math.Clamp(PressDepth, 0, 50)
        };
    }
}

sealed record SummonMotion(int FadeIn = 150, int FadeOut = 120, int BackgroundFade = 200,
    int Zoom = 5, int Stagger = 0, string Easing = "Smooth", bool Enabled = true)
{
    public static readonly string[] Curves = ["Linear", "Smooth", "Ease out"];
    public SummonMotion Normalize() => new(Math.Clamp(FadeIn, 0, 2000), Math.Clamp(FadeOut, 0, 2000),
        Math.Clamp(BackgroundFade, 0, 2000), Math.Clamp(Zoom, 0, 50), Math.Clamp(Stagger, 0, 500),
        Curves.Contains(Easing) ? Easing : "Smooth", Enabled);

    public float Progress(long elapsed, int duration)
    {
        float t = elapsed < 0 ? 0 : duration == 0 ? 1 : Math.Min(1, (float)elapsed / duration);
        return Easing switch { "Smooth" => t * t * (3 - 2 * t), "Ease out" => t * (2 - t), _ => t };
    }
}
