using System.Drawing.Imaging;

namespace DesktopClock;

// The unmodified opaque clock occupies a predictable horizontal band. Buffer only
// that band, paint the margins on exposure, and leave the desktop compositor alone.
sealed class ClockBand : IDisposable
{
    Bitmap? image;
    Graphics? canvas;

    internal static bool Supports(ClockSettings s) =>
        s.BackgroundOpacity == 100 && !s.Dashboard && !s.Date && !s.Weekday &&
        (s.Style == ClockStyle.SevenSegment || (s.Glow == 0 && s.Style is ClockStyle.ModernMinimal or ClockStyle.ThinMinimal)) &&
        s.Placements.Count == 0 && s.Widgets.Count == 0 && !s.TaskPanels.Any(p => p.Enabled) && s.GlobalScale <= 100;

    internal static Rectangle Bounds(Size size, ClockSettings s)
    {
        float width = ClockRenderer.LogicalWidth(s);
        // Include glyph overhang, rounding and both extremes of burn-in protection.
        float scale = Math.Min(size.Width / width, size.Height / 100f) * s.Size * s.GlobalScale / 10000f;
        // Halo tiles extend 14 units on each side, plus rounding and resampling.
        int extra = s.Style == ClockStyle.SevenSegment ? 32 : 12;
        int pad = s.Shift ? 12 : 2;
        int x = Math.Max(0, (int)((size.Width - (width + extra) * scale) / 2) - pad);
        int y = Math.Max(0, (int)((size.Height - (100 + extra) * scale) / 2) - pad);
        return new(x, y, size.Width - x * 2, size.Height - y * 2);
    }

    internal Bitmap Render(ClockRenderer renderer, Size size, Rectangle band, ClockSettings settings, DateTime time)
    {
        if (image?.Size != band.Size)
        {
            Dispose();
            image = new Bitmap(band.Width, band.Height, PixelFormat.Format32bppPArgb);
            canvas = Graphics.FromImage(image);
        }
        canvas!.ResetTransform();
        canvas.TranslateTransform(-band.X, -band.Y);
        renderer.Draw(canvas, size, settings, time);
        canvas.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        return image;
    }

    public void Paint(Graphics target, ClockRenderer renderer, Size size, ClockSettings settings, DateTime time)
    {
        var band = Bounds(size, settings);
        var pixels = Render(renderer, size, band, settings, time);
        if (band.Top > 0)
        {
            target.FillRectangle(renderer.Paper, 0, 0, size.Width, band.Top);
            target.FillRectangle(renderer.Paper, 0, band.Bottom, size.Width, band.Top);
        }
        if (band.Left > 0)
        {
            target.FillRectangle(renderer.Paper, 0, band.Top, band.Left, band.Height);
            target.FillRectangle(renderer.Paper, band.Right, band.Top, band.Left, band.Height);
        }
        target.DrawImageUnscaled(pixels, band.Location);
    }

    public void Dispose()
    {
        canvas?.Dispose();
        image?.Dispose();
        canvas = null;
        image = null;
    }
}
