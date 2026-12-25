using System.Text.Json.Serialization;

namespace DesktopClock;

sealed record Placement(float Left, float Top, float Right, float Bottom, int Scale = 100)
{
    public static readonly string[] Names = ["Hours · first", "Hours · second", "Hours / minutes separator",
        "Minutes · first", "Minutes · second", "Minutes / seconds separator", "Seconds · first",
        "Seconds · second", "AM / PM", "Weekday", "Date"];

    [JsonIgnore]
    public bool Valid => Left >= -5000 && Top >= -5000 && Right <= 5000 && Bottom <= 5000 &&
        Right - Left >= 0.09f && Bottom - Top >= 0.09f && Scale is >= 1 and <= 1000;

    public static Placement From(RectangleF r) => new(r.Left, r.Top, r.Right, r.Bottom);

    public RectangleF Bounds()
    {
        float w = (Right - Left) * Scale / 100, h = (Bottom - Top) * Scale / 100;
        return new((Left + Right - w) / 2, (Top + Bottom - h) / 2, w, h);
    }
}
