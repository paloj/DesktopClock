using System.Drawing.Drawing2D;
using System.Globalization;

namespace DesktopClock;

sealed class ClockRenderer : IDisposable
{
    ClockSettings? cached;
    readonly Dictionary<string, GraphicsPath> paths = new();
    SolidBrush ink = new(Color.White), dim = new(Color.Gray), paper = new(Color.Black);
    Color dimSolid, dimTint;
    static readonly IClockRenderer[] Styles = [new ModernRenderer(), new SevenSegmentRenderer(),
        new FlipClockRenderer(), new ThinRenderer()];
    IClockRenderer style = Styles[0];
    internal Brush Ink => ink;
    internal Brush Dim => dim;
    internal Brush Paper => paper;
    internal TaskView? Tasks;
    internal readonly GlowCache Glow = new();
    internal ClockMotion Motion { get; private set; }
    internal char Previous { get; private set; }
    internal int DigitIndex { get; private set; }
    internal int SegmentCornerSharpness => cached!.SegmentCornerSharpness;
    internal readonly SolidBrush Transition = new(Color.Transparent);
    Bitmap? wear;
    readonly Dictionary<Guid, WidgetRenderer> widgets = new();
    DateOnly day;

    public void Clear()
    {
        foreach (var path in paths.Values) path.Dispose();
        paths.Clear();
        Glow.Clear();
        wear?.Dispose();
        wear = null;
        dateGlow.Clear();
        foreach (var texture in dateTextures.Values) texture.Dispose();
        dateTextures.Clear();
        foreach (var path in captions.Values) path.Dispose();
        captions.Clear();
        Defaults.Clear();
        foreach (var renderer in widgets.Values) renderer.Dispose();
        widgets.Clear();
        cached = null;
    }

    internal GraphicsPath Shape(string key, Action<GraphicsPath> build)
    {
        if (paths.TryGetValue(key, out var path)) return path;
        path = new GraphicsPath();
        build(path);
        paths.Add(key, path);
        return path;
    }

    internal GraphicsPath Glyph(string text)
    {
        if (paths.TryGetValue(text, out var path)) return path;
        path = new GraphicsPath();
        using var font = new FontFamily(style.Family);
        using var format = StringFormat.GenericTypographic;
        path.AddString(text, font, 0, 100, Point.Empty, format);
        paths.Add(text, path);
        return path;
    }

    static Color Blend(Color bg, Color fg, int percent)
    {
        int Mix(int a, int b) => a + (b - a) * percent / 100;
        return Color.FromArgb(Mix(bg.R, fg.R), Mix(bg.G, fg.G), Mix(bg.B, fg.B));
    }

    void Label(Graphics g, string text, float x, float y, float width, float height)
    {
        var path = Glyph(text);
        var b = path.GetBounds();
        if (b.Width <= 0 || b.Height <= 0) return;
        float scale = Math.Min(width / b.Width, height / b.Height);
        var state = g.Save();
        g.TranslateTransform(x + (width - b.Width * scale) / 2, y + (height - b.Height * scale) / 2);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-b.X, -b.Y);
        g.FillPath(ink, path);
        g.Restore(state);
    }

    readonly SolidBrush dateInk = new(Color.White);
    readonly GlowCache dateGlow = new();
    readonly Dictionary<int, Bitmap> dateTextures = new();
    readonly Dictionary<int, GraphicsPath> captions = new();
    internal readonly Dictionary<string, RectangleF> Defaults = new();
    internal PointF Origin { get; private set; }
    internal float UnitsToPixels { get; private set; }
    float captionHeight;

    void PrepareDate(ClockSettings s, DateTime now, float width)
    {
        captionHeight = 0;
        if (!s.Weekday && !s.Date) return;
        dateInk.Color = s.DateColor == null ? ink.Color
            : Blend(paper.Color, ColorTranslator.FromHtml(s.DateColor), s.Brightness);
        dateGlow.ConfigureDate(s.DateGlow, dateInk.Color);
        using var family = DateFamily(s.DateFont);
        FontStyle face = family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular
            : family.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold
            : family.IsStyleAvailable(FontStyle.Italic) ? FontStyle.Italic
            : FontStyle.Bold | FontStyle.Italic;
        using var format = StringFormat.GenericTypographic;
        float offset = 0, top = float.MaxValue, bottom = float.MinValue;
        foreach (int id in new[] { 9, 10 })
        {
            if (id == 9 ? !s.Weekday : !s.Date) continue;
            var path = new GraphicsPath();
            path.AddString(id == 9 ? now.ToString("dddd") : now.ToShortDateString(),
                family, (int)face, 100, Point.Empty, format);
            var b = path.GetBounds();
            if (b.Width <= 0 || b.Height <= 0) { path.Dispose(); continue; }
            captions.Add(id, path);
            top = Math.Min(top, b.Top);
            bottom = Math.Max(bottom, b.Bottom);
            offset += b.Width + 32;
        }
        if (captions.Count == 0) return;
        float naturalWidth = offset - 32;
        float factor = Math.Min((width - 2) / naturalWidth, 25 / (bottom - top));
        float zoom = s.DateSize / 100f;
        captionHeight = 25 * zoom;
        float x = (width - naturalWidth * factor * zoom) / 2;
        foreach (var (id, path) in captions)
        {
            var b = path.GetBounds();
            using var transform = new Matrix();
            transform.Translate(0, (25 - (bottom - top) * factor) / 2);
            transform.Scale(factor, factor);
            transform.Translate(-b.Left, -top);
            path.Transform(transform);
            Defaults[Placement.Names[id]] = new(x, 100 + s.DateGap, b.Width * factor * zoom, captionHeight);
            x += (b.Width + 32) * factor * zoom;
        }
    }

    GraphicsState Place(Graphics g, ClockSettings s, int id, RectangleF source, RectangleF automatic)
    {
        var state = g.Save();
        string key = Placement.Names[id];
        Defaults[key] = automatic;
        var target = s.Placements.TryGetValue(key, out var custom) ? custom.Bounds() : automatic;
        g.TranslateTransform(target.X, target.Y);
        g.ScaleTransform(target.Width / source.Width, target.Height / source.Height);
        g.TranslateTransform(-source.X, -source.Y);
        return state;
    }

    void DrawDate(Graphics g, ClockSettings s)
    {
        foreach (var (id, path) in captions)
        {
            float width = path.GetBounds().Width;
            var saved = Place(g, s, id, new(0, 0, width, 25), Defaults[Placement.Names[id]]);
            dateGlow.Draw(g, Placement.Names[id], path);
            g.FillPath(dateInk, path);
            if (s.Style == ClockStyle.SevenSegment && s.AgeDate && (s.Wear > 0 || s.InsideWear > 0))
            {
                if (!dateTextures.TryGetValue(id, out var texture))
                {
                    texture = WornGlass.Create((int)Math.Ceiling(width), 25, path, s, dateInk.Color, paper.Color);
                    dateTextures.Add(id, texture);
                }
                g.DrawImage(texture, 0, 0, texture.Width / 3f, 25);
            }
            g.Restore(saved);
        }
    }

    FontFamily DateFamily(string? name)
    {
        if (name != null)
        {
            try { return new FontFamily(name); }
            catch (ArgumentException) { } // The saved font may have been uninstalled.
        }
        return new FontFamily(style.Family);
    }

    internal static float LogicalWidth(ClockSettings s) => (s.Seconds ? 476 : 308) + (s.Use24Hour ? 0 : 55);

    public void Draw(Graphics g, Size size, ClockSettings s, DateTime now, bool preview = false)
    {
        if (size.Width < 1 || size.Height < 1) return;
        float width = LogicalWidth(s);
        // Moving an element does not change its glyphs, textures or glow tiles.
        if (cached != null)
        {
            cached.Placements = s.Placements;
            cached.BackgroundOpacity = s.BackgroundOpacity;
        }
        if (cached != s || day != DateOnly.FromDateTime(now))
        {
            Clear();
            cached = s with { };
            day = DateOnly.FromDateTime(now);
            style = Styles[(int)s.Style];
            paper.Color = ColorTranslator.FromHtml(s.Background);
            ink.Color = Blend(paper.Color, ColorTranslator.FromHtml(s.Foreground), s.Brightness);
            string? customColor = s.Style == ClockStyle.SevenSegment ? s.SegmentColor : s.FlipCardColor;
            Color backgroundInk = customColor == null ? ink.Color
                : Blend(paper.Color, ColorTranslator.FromHtml(customColor), s.Brightness);
            Glow.Configure(s, ink.Color, backgroundInk);
            int transparency = s.Style == ClockStyle.SevenSegment
                ? s.SegmentTransparency : s.FlipTransparency;
            dimSolid = Blend(paper.Color, backgroundInk, 100 - transparency);
            dimTint = Color.FromArgb((100 - transparency) * 255 / 100, backgroundInk);
            PrepareDate(s, now, width);
        }
        dim.Color = s.BackgroundOpacity == 100 ? dimSolid : dimTint;
        var background = Color.FromArgb((s.BackgroundOpacity * 255 + 50) / 100, paper.Color);
        if (preview && s.BackgroundOpacity < 100)
        {
            using var checks = new HatchBrush(HatchStyle.LargeCheckerBoard, Color.FromArgb(95, 106, 119), Color.FromArgb(126, 137, 150));
            using var tint = new SolidBrush(background);
            g.FillRectangle(checks, 0, 0, size.Width, size.Height);
            g.FillRectangle(tint, 0, 0, size.Width, size.Height);
        }
        else g.Clear(background);
        Motion = ClockMotion.At(now, s);
        string format = (s.Use24Hour ? "HH:mm" : "hh:mm") + (s.Seconds ? ":ss" : "");
        string time = now.ToString(format, CultureInfo.InvariantCulture);
        int interval = s.Seconds ? 1 : 60;
        string previous = (Motion.Rise < 1 || Motion.Fall < 1 || Motion.Flip < 1) &&
            now.Ticks >= interval * TimeSpan.TicksPerSecond
            ? now.AddSeconds(-interval).ToString(format, CultureInfo.InvariantCulture) : time;
        float height = captionHeight == 0 ? 100 : 103 + s.DateGap + captionHeight;
        int margin = s.Shift ? Math.Min(10, Math.Min(size.Width, size.Height) / 12) : 0;
        float padding = Glow.Enabled ? 28 : 0;
        float available = Math.Min((size.Width - 2 * margin) / width, (size.Height - 2 * margin) / height);
        float scale = Math.Min(available * s.Size / 100, Math.Min((size.Width - 2 * margin) / (width + padding),
            (size.Height - 2 * margin) / (height + padding)));
        scale *= s.GlobalScale / 100f;
        int step = (int)(now.Ticks / TimeSpan.TicksPerMinute / 5 % 8);
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        UnitsToPixels = scale;
        Origin = new((size.Width - width * scale) / 2 + margin * MathF.Cos(step * MathF.PI / 4),
            (size.Height - height * scale) / 2 + margin * MathF.Sin(step * MathF.PI / 4));
        g.TranslateTransform(Origin.X, Origin.Y);
        g.ScaleTransform(scale, scale);
        float x = 0;
        if (wear == null && s.Style == ClockStyle.SevenSegment && (s.Wear > 0 || s.InsideWear > 0))
        {
            using var mask = SevenSegmentRenderer.WearMask(time, s.SegmentCornerSharpness);
            wear = WornGlass.Create(s.Seconds ? 476 : 308, 100, mask, s, ink.Color, paper.Color);
        }
        DigitIndex = 0;
        for (int i = 0; i < time.Length; i++)
        {
            char digit = time[i];
            var cell = new RectangleF(x, 0, digit == ':' ? 28 : 70, 100);
            var placement = Place(g, s, i, cell, cell);
            if (digit == ':')
            {
                if (Glow.Enabled)
                {
                    var dots = Shape("dots", p => { p.AddEllipse(8, 29, 12, 12); p.AddEllipse(8, 59, 12, 12); });
                    var saved = g.Save();
                    g.TranslateTransform(x, 0);
                    Glow.Draw(g, "dots", dots);
                    g.Restore(saved);
                }
                g.FillEllipse(ink, x + 8, 29, 12, 12);
                g.FillEllipse(ink, x + 8, 59, 12, 12);
            }
            else
            {
                Previous = previous[i];
                style.DrawDigit(g, x, digit, this);
                DigitIndex++;
            }
            if (wear != null)
                g.DrawImage(wear, cell, new RectangleF(3 * x, 0, 3 * cell.Width, 300), GraphicsUnit.Pixel);
            g.Restore(placement);
            x += cell.Width;
        }
        if (!s.Use24Hour)
        {
            var box = new RectangleF(x + 3, 63, 50, 25);
            var placement = Place(g, s, 8, box, box);
            Label(g, now.Hour < 12 ? "AM" : "PM", box.X, box.Y, box.Width, box.Height);
            g.Restore(placement);
        }
        DrawDate(g, s);
        int slot = 0;
        foreach (var widget in s.Widgets)
        {
            if (!widget.Enabled) continue;
            int columns = width >= 440 ? 2 : 1;
            int row = slot / columns;
            float left = columns == 1 ? (width - 210) / 2 : slot % 2 == 0 ? 0 : width - 210;
            float top = row % 2 == 0 ? -32 * (1 + row / 2) : height + 4 + 32 * (row / 2);
            var automatic = new RectangleF(left, top, 210, 28);
            slot++;
            Defaults[widget.Key] = automatic;
            var box = s.Placements.TryGetValue(widget.Key, out var custom) ? custom.Bounds() : automatic;
            var saved = g.Save();
            g.TranslateTransform(box.Left, box.Top);
            float widgetScale = (custom?.Scale ?? 100) / 100f;
            g.ScaleTransform(widgetScale, widgetScale);
            if (!widgets.TryGetValue(widget.Id, out var painter)) widgets.Add(widget.Id, painter = new());
            painter.Draw(g, widget, new RectangleF(0, 0, box.Width / widgetScale, box.Height / widgetScale), s);
            g.Restore(saved);
        }
        g.Restore(state);
        if (s.TaskPanels.Count > 0) (Tasks ??= new()).Draw(g,this,s,preview);
    }

    public void Dispose()
    {
        Clear();
        ink.Dispose();
        dateInk.Dispose();
        dim.Dispose();
        paper.Dispose();
        Transition.Dispose();
    }
}

sealed class SevenSegmentRenderer : IClockRenderer
{
    public string Family => "Segoe UI";
    static readonly int[] Masks = [63, 6, 91, 79, 102, 109, 125, 7, 127, 111];
    static readonly PointF[] Bar = [new(0,5), new(5,0), new(39,0), new(44,5), new(39,10), new(5,10)];
    static readonly Point[] Positions = [new(13,1), new(63,7), new(63,51), new(13,89),
        new(17,51), new(17,7), new(13,45)];

    internal static void AddBar(GraphicsPath path, int sharpness)
    {
        if (sharpness >= 100) { path.AddPolygon(Bar); return; }
        float amount = (100 - Math.Clamp(sharpness, 0, 100)) / 100f * 0.45f;
        var before = new PointF[Bar.Length];
        var after = new PointF[Bar.Length];
        for (int i = 0; i < Bar.Length; i++)
        {
            var vertex = Bar[i];
            var previous = Bar[(i + Bar.Length - 1) % Bar.Length];
            var next = Bar[(i + 1) % Bar.Length];
            float previousLength = MathF.Sqrt(MathF.Pow(previous.X - vertex.X, 2) + MathF.Pow(previous.Y - vertex.Y, 2));
            float nextLength = MathF.Sqrt(MathF.Pow(next.X - vertex.X, 2) + MathF.Pow(next.Y - vertex.Y, 2));
            float distance = Math.Min(previousLength, nextLength) * amount;
            before[i] = new(vertex.X + (previous.X - vertex.X) * distance / previousLength,
                vertex.Y + (previous.Y - vertex.Y) * distance / previousLength);
            after[i] = new(vertex.X + (next.X - vertex.X) * distance / nextLength,
                vertex.Y + (next.Y - vertex.Y) * distance / nextLength);
        }
        for (int i = 0; i < Bar.Length; i++)
        {
            var vertex = Bar[i];
            path.AddLine(after[(i + Bar.Length - 1) % Bar.Length], before[i]);
            path.AddBezier(before[i],
                new PointF(before[i].X + (vertex.X - before[i].X) * 2 / 3, before[i].Y + (vertex.Y - before[i].Y) * 2 / 3),
                new PointF(after[i].X + (vertex.X - after[i].X) * 2 / 3, after[i].Y + (vertex.Y - after[i].Y) * 2 / 3),
                after[i]);
        }
        path.CloseFigure();
    }

    // Include unlit bars so a scratch stays in place throughout a fade.
    internal static GraphicsPath WearMask(string time, int sharpness)
    {
        var mask = new GraphicsPath();
        int x = 0;
        foreach (char c in time)
        {
            if (c == ':')
            {
                mask.AddEllipse(x + 8, 29, 12, 12);
                mask.AddEllipse(x + 8, 59, 12, 12);
                x += 28;
                continue;
            }
            for (int i = 0; i < Positions.Length; i++)
            {
                using var bar = new GraphicsPath();
                AddBar(bar, sharpness);
                using var transform = new Matrix();
                transform.Translate(x + Positions[i].X, Positions[i].Y);
                if (i is 1 or 2 or 4 or 5)
                {
                    transform.Rotate(90);
                    transform.Scale(0.95f, 1);
                }
                bar.Transform(transform);
                mask.AddPath(bar, false);
            }
            x += 70;
        }
        return mask;
    }

    public void DrawDigit(Graphics g, float x, char digit, ClockRenderer resources)
    {
        var bar = resources.Shape("bar", p => AddBar(p, resources.SegmentCornerSharpness));
        int current = Masks[digit - '0'], previous = Masks[resources.Previous - '0'];
        var motion = resources.Motion;
        int weak = 0;
        if (resources.DigitIndex == motion.FlickerDigit)
        {
            int n = motion.FlickerSeed % System.Numerics.BitOperations.PopCount((uint)current);
            int bits = current;
            while (n-- > 0) bits &= bits - 1;
            weak = bits & -bits;
        }
        // Lit halos must blend over the inactive bars, including at the joints.
        if (resources.Glow.Enabled) DrawLayer(lit: false, halo: true);
        DrawLayer(lit: false, halo: false);
        if (resources.Glow.Enabled) DrawLayer(lit: true, halo: true);
        DrawLayer(lit: true, halo: false);

        void DrawLayer(bool lit, bool halo)
        {
            for (int i = 0; i < 7; i++)
            {
                int bit = 1 << i;
                bool on = (current & bit) != 0, wasOn = (previous & bit) != 0;
                float power = on ? (wasOn ? 1 : motion.Rise) : (wasOn ? 1 - motion.Fall : 0);
                if (bit == weak) power *= 1 - motion.Dip;
                float opacity = lit ? power : 1 - power;
                if (opacity <= 0) continue;
                var state = g.Save();
                g.TranslateTransform(x + Positions[i].X, Positions[i].Y);
                if (i is 1 or 2 or 4 or 5)
                {
                    g.RotateTransform(90);
                    g.ScaleTransform(0.95f, 1);
                }
                if (halo)
                    resources.Glow.Draw(g, "bar", bar, !lit, opacity);
                else if (lit && power < 1)
                {
                    resources.Transition.Color = Color.FromArgb((int)(power * 255), ((SolidBrush)resources.Ink).Color);
                    g.FillPath(resources.Transition, bar);
                }
                else
                    g.FillPath(lit ? resources.Ink : resources.Dim, bar);
                g.Restore(state);
            }
        }
    }

}
