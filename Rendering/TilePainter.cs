using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopClock;

readonly record struct TileFrame(SummonMotion? Motion, long Elapsed, bool Leaving = false, long? InterruptedAt = null)
{
    float ExitFactor => Motion == null ? 1 : 1 - Motion.Progress(Elapsed, Motion.FadeOut);
    public float Tile(int index)
    {
        if (Motion == null) return 1;
        if (Leaving) return ExitFactor * (InterruptedAt is long time ? new TileFrame(Motion, time).Tile(index) : 1);
        return Motion.Progress(Elapsed - index * (long)Motion.Stagger, Motion.FadeIn);
    }
    public float Background => Motion == null ? 1 : Leaving ?
        ExitFactor * (InterruptedAt is long time ? Motion.Progress(time, Motion.BackgroundFade) : 1)
        : Motion.Progress(Elapsed, Motion.BackgroundFade);
    public bool Done(int count) => Motion == null || (Leaving ? ExitFactor == 0 : Background == 1 && Tile(Math.Max(0, count - 1)) == 1);
}

static class TilePainter
{
    internal static void Draw(Graphics g, RectangleF r, TileStyle style, int id, string label, Bitmap? icon,
        float heat, float alpha)
    {
        float side = Math.Min(r.Width, r.Height);
        if (side < 1 || alpha <= 0 || !g.IsVisible(r)) return;
        float unit = Math.Min(16, side / 98);
        float radius = side * style.Radius / 100;
        Color Tint(string hex, float percent) => Color.FromArgb((int)Math.Clamp(Math.Round(alpha * percent * 2.55), 0, 255),
            ColorTranslator.FromHtml(hex));
        void Fill(RectangleF rect, Color color, float curve)
        {
            using var brush = new SolidBrush(color);
            if (curve < .5f) g.FillRectangle(brush, rect);
            else g.FillRoundedRectangle(brush, rect, new SizeF(curve, curve));
        }
        float glow = Math.Min(100, style.Glow + heat * style.HoverGlow);
        for (int i = 8; i > 0 && (glow > 0 || style.Shadow > 0); i--)
        {
            float spread = i * unit * 1.6f;
            var outer = RectangleF.Inflate(r, spread, spread);
            if (glow > 0) Fill(outer, Tint(style.GlowColor, glow * (9 - i) / 55), radius + spread);
            if (style.Shadow > 0)
            {
                var shadow = RectangleF.Inflate(r, spread / 2, spread / 2);
                shadow.Offset(0, 5 * unit);
                Fill(shadow, Tint("#000000", style.Shadow * (9 - i) / 42), radius + spread / 2);
            }
        }
        // Keep a transparent tile's full rectangle clickable on layered desktops.
        Fill(r, Color.FromArgb(1, 0, 0, 0), 0);
        Fill(r, Tint(style.Fill, style.Opacity), radius);
        if (heat > 0) Fill(r, Tint("#FFFFFF", heat * style.HoverLight), radius);
        if (style.BorderWidth > 0)
        {
            using var edge = new Pen(Tint(style.Border, style.BorderOpacity), Math.Max(.5f, style.BorderWidth * unit));
            if (id == TileStrip.Add) edge.DashStyle = DashStyle.Dash;
            if (radius < .5f) g.DrawRectangle(edge, r);
            else g.DrawRoundedRectangle(edge, r, new SizeF(radius, radius));
        }
        var state = g.Save();
        g.SetClip(r, CombineMode.Intersect);
        float cx = r.X + r.Width / 2;
        float cy = r.Y + r.Height * (style.LabelPosition switch { "Top" => .61f, "Bottom" => .39f, _ => .5f });
        float d = side * style.IconSize / 200;
        if (icon != null)
        {
            using var attr = new ImageAttributes();
            attr.SetColorMatrix(new ColorMatrix { Matrix33 = alpha * style.IconOpacity / 100 });
            g.DrawImage(icon, new PointF[] { new(cx - d, cy - d), new(cx + d, cy - d), new(cx - d, cy + d) },
                new RectangleF(0, 0, icon.Width, icon.Height), GraphicsUnit.Pixel, attr);
        }
        else
        {
            using var stroke = new Pen(Tint(style.LabelColor, 100), Math.Max(1, unit * 3.5f))
                { StartCap = LineCap.Round, EndCap = LineCap.Round };
            if (id == TileStrip.Add)
            {
                g.DrawLine(stroke, cx - d, cy, cx + d, cy);
                g.DrawLine(stroke, cx, cy - d, cx, cy + d);
            }
            else
            {
                float dx = id == TileStrip.Next ? d / 2 : -d / 2;
                g.DrawLines(stroke, new PointF[] { new(cx - dx, cy - d), new(cx + dx, cy), new(cx - dx, cy + d) });
            }
        }
        if (style.LabelPosition != "Hidden")
        {
            using var font = new Font(style.LabelFont, Math.Max(1, style.LabelSize * unit), FontStyle.Regular, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip, Trimming = StringTrimming.EllipsisCharacter };
            float y = r.Y + r.Height * (style.LabelPosition switch { "Top" => .19f, "Bottom" => .81f, _ => .5f });
            using var brush = new SolidBrush(Tint(style.LabelColor, 100));
            g.DrawString(label, font, brush, new RectangleF(r.X + 3 * unit, y - r.Height / 2, r.Width - 6 * unit, r.Height), format);
        }
        g.Restore(state);
    }
}
