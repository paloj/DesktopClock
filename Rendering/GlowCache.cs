using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopClock;

// Cache small, transparent halos in clock coordinates. Keep the actual digits vector-sharp.
sealed class GlowCache
{
    readonly Dictionary<(string, bool), (Bitmap Image, Rectangle Bounds)> tiles = new();
    int foreground, background;
    Color digitColor, backgroundColor;
    public bool Enabled => foreground > 0 || background > 0;

    public void ConfigureDate(int glow, Color ink)
    {
        foreground = glow;
        digitColor = ink;
    }

    public void Configure(ClockSettings s, Color ink, Color backgroundInk)
    {
        digitColor = ink;
        backgroundColor = backgroundInk;
        foreground = s.Glow;
        background = s.Style switch
        {
            ClockStyle.SevenSegment when s.SegmentTransparency < 100 => s.SegmentBackgroundGlow,
            ClockStyle.RetroFlip when s.FlipTransparency < 100 => s.FlipBackgroundGlow,
            _ => 0
        };
    }

    public void Draw(Graphics g, string key, GraphicsPath path, bool behind = false, float opacity = 1)
    {
        int intensity = behind ? background : foreground;
        if (intensity == 0 || opacity <= 0) return;
        if (!tiles.TryGetValue((key, behind), out var tile))
        {
            var bounds = Rectangle.Ceiling(path.GetBounds());
            bounds.Inflate(14, 14);
            var image = new Bitmap(bounds.Width * 2, bounds.Height * 2, PixelFormat.Format32bppPArgb);
            using var canvas = Graphics.FromImage(image);
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.ScaleTransform(2, 2);
            canvas.TranslateTransform(-bounds.X, -bounds.Y);
            Color color = behind ? backgroundColor : digitColor;
            using var pen = new Pen(color) { LineJoin = LineJoin.Round };
            for (int radius = 12; radius >= 1; radius--)
            {
                double falloff = Math.Exp(-(radius * radius) / 42.0);
                int alpha = (int)Math.Round(0.52 * intensity * falloff);
                pen.Color = Color.FromArgb(alpha, color);
                pen.Width = radius * 2;
                canvas.DrawPath(pen, path);
            }
            tiles[(key, behind)] = tile = (image, bounds);
        }
        if (opacity >= 1) g.DrawImage(tile.Image, tile.Bounds);
        else
        {
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
            g.DrawImage(tile.Image, tile.Bounds, 0, 0, tile.Image.Width, tile.Image.Height, GraphicsUnit.Pixel, attributes);
        }
    }

    public void Clear()
    {
        foreach (var tile in tiles.Values) tile.Image.Dispose();
        tiles.Clear();
    }
}
