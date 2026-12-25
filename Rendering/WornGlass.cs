using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopClock;

static class WornGlass
{
    public static Bitmap Create(int width, int height, GraphicsPath shapes, ClockSettings settings, Color ink, Color paper)
    {
        // A fixed pattern in display coordinates keeps dust stationary as digits change.
        var image = new Bitmap(width * 3, height * 3, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(3, 3);
        if (settings.Wear > 0)
        {
            g.SetClip(shapes, CombineMode.Exclude);
            Paint(g, width, height, settings.Wear, false, ink, paper);
        }
        if (settings.InsideWear > 0)
        {
            g.SetClip(shapes, CombineMode.Replace);
            Paint(g, width, height, settings.InsideWear, true, ink, paper);
        }
        return image;
    }

    static void Paint(Graphics g, int width, int height, int amount, bool inside, Color ink, Color paper)
    {
        var rng = new Random(inside ? 8451 : 7129);
        float strength = amount / 100f;
        float weight = inside ? 1 + 3.4f * strength * strength : 1;
        if (height < 100) weight *= 0.62f;
        int area = width * height;
        using var dust = new SolidBrush(Color.Transparent);
        using var scratch = new Pen(Color.Transparent);
        float Range(float max) => rng.NextSingle() * max;
        Color Tint(int alpha) => inside
            ? Color.FromArgb((int)Math.Min(255, strength * (alpha + 100)), paper)
            : Color.FromArgb(alpha * amount / 100, rng.Next(4) == 0 ? ink : paper);
        for (int i = 0; i < area * (inside ? 15 : 9) / 100; i++)
        {
            float diameter = (0.1f + MathF.Pow(Range(1), 5) * 0.95f) * weight;
            dust.Color = Tint(rng.Next(55, 205));
            g.FillEllipse(dust, Range(width) - diameter / 2, Range(height) - diameter / 2, diameter, diameter);
        }
        for (int i = 0; i < area / (inside ? 175 : 400); i++)
        {
            float x = Range(width), y = Range(height), angle = Range(MathF.PI);
            float length = 2 + MathF.Pow(Range(1), 3) * 26;
            float dx = MathF.Cos(angle) * length, dy = MathF.Sin(angle) * length;
            scratch.Color = Tint(rng.Next(45, 165));
            scratch.Width = (0.12f + Range(0.38f)) * weight;
            g.DrawBezier(scratch, x, y, x + dx * .3f, y + dy * .3f + Range(1),
                x + dx * .7f + Range(1), y + dy * .7f, x + dx, y + dy);
        }
    }
}
