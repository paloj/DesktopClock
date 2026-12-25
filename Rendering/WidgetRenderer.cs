using System.Drawing.Drawing2D;

namespace DesktopClock;

sealed class WidgetRenderer : IDisposable
{
    readonly GraphicsPath glyphs = new();
    readonly SolidBrush text = new(Color.White), panel = new(Color.Transparent);
    readonly GlowCache halo = new();
    string? content;
    SizeF size;
    internal void Reset() => content = null;

    public void Draw(Graphics g, Widget w, RectangleF box, ClockSettings settings)
    {
        if (box.Width <= 0 || box.Height <= 0) return;
        var state = g.Save();
        try
        {
            g.TranslateTransform(box.Left, box.Top);
            g.SetClip(new RectangleF(PointF.Empty, box.Size), CombineMode.Intersect);
            if (content != w.Text || size != box.Size)
            {
                content = w.Text;
                size = box.Size;
                Build(w, settings);
            }
            if (w.PanelOpacity > 0) g.FillRectangle(panel, 0, 0, box.Width, box.Height);
            if (glyphs.PointCount == 0 || w.Opacity == 0) return;
            if (halo.Enabled) halo.Draw(g, "widget", glyphs, opacity: w.Opacity / 100f);
            g.FillPath(text, glyphs);
        }
        finally { g.Restore(state); }
    }

    void Build(Widget w, ClockSettings settings)
    {
        glyphs.Reset();
        halo.Clear();
        Color color = ColorTranslator.FromHtml(w.MatchClock ? settings.Foreground : w.Color);
        if (w.MatchClock)
        {
            var bg = ColorTranslator.FromHtml(settings.Background);
            int Mix(int a, int b) => a + (b - a) * settings.Brightness / 100;
            color = Color.FromArgb(Mix(bg.R, color.R), Mix(bg.G, color.G), Mix(bg.B, color.B));
        }
        text.Color = Color.FromArgb(w.Opacity * 255 / 100, color);
        panel.Color = Color.FromArgb(w.PanelOpacity * 255 / 100, ColorTranslator.FromHtml(w.PanelColor));
        if (string.IsNullOrWhiteSpace(content)) return;
        float width = size.Width - 2 * w.Padding, height = size.Height - 2 * w.Padding;
        if (width <= 0 || height <= 0) return;
        using var format = StringFormat.GenericTypographic;
        format.FormatFlags |= StringFormatFlags.NoWrap;
        format.Alignment = (StringAlignment)w.Alignment;
        var face = (w.Bold ? FontStyle.Bold : 0) | (w.Italic ? FontStyle.Italic : 0);
        string value = content.Length > 4096 ? content[..4096] : content;
        try
        {
            using var font = new FontFamily(w.Font);
            glyphs.AddString(value, font, (int)face, w.Size, Point.Empty, format);
        }
        catch (ArgumentException)
        {
            glyphs.Reset();
            using var fallback = new FontFamily("Segoe UI");
            glyphs.AddString(value, fallback, (int)face, w.Size, Point.Empty, format);
        }
        var bounds = glyphs.GetBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        float factor = w.Fit ? Math.Min(1, Math.Min(width / bounds.Width, height / bounds.Height)) : 1;
        using var transform = new Matrix();
        transform.Translate(w.Padding + (width - bounds.Width * factor) * w.Alignment / 2,
            w.Padding + Math.Max(0, (height - bounds.Height * factor) / 2));
        transform.Scale(factor, factor);
        transform.Translate(-bounds.Left, -bounds.Top);
        glyphs.Transform(transform);
        // Keep the halo bitmap bounded even with extreme coordinates and unwrapped files.
        if (bounds.Width * factor <= 1024 && bounds.Height * factor <= 256)
            halo.ConfigureDate(w.Glow, color);
        else halo.ConfigureDate(0, color);
    }

    public void Dispose()
    {
        text.Dispose();
        panel.Dispose();
        halo.Clear();
        glyphs.Dispose();
    }
}
