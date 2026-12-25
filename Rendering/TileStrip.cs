using System.Drawing.Drawing2D;

namespace DesktopClock;

sealed class TileStrip
{
    internal const int Empty = -1, Add = -2, Previous = -3, Next = -4;
    readonly Dictionary<(string Target, string? Image), Bitmap> icons = new();
    (string Target, string? Image) IconKey(int id) => (settings.Shortcuts[id].Target, settings.Shortcuts[id].IconPath);

    readonly Dictionary<int, RectangleF> boxes = new();
    readonly Dictionary<int, RectangleF> automatic = new();
    readonly Dictionary<int, (float From, long Start)> transitions = new();
    ClockSettings settings = new();
    int page, hover = Empty, capacity = 1;
    public int? Pressed { get; set; }
    public bool Animating { get; private set; }
    public int Count => automatic.Count;
    public void ShowPage(int index) => page = settings.Shortcuts.Take(index)
        .Count(t => !settings.Placements.ContainsKey(t.Key)) / capacity;
    public void Turn(int direction) => page = Math.Max(0, page + direction);
    public string Key(int id) => id >= 0 ? settings.Shortcuts[id].Key : id == Add ? ShortcutTile.AddKey : "";
    public bool Visible(string key) => automatic.Keys.Any(i => Key(i) == key);
    public int Hit(Point point)
    {
        int result = Empty;
        foreach (var (index, box) in boxes)
            if (box.Contains(point)) result = index;
        return result;
    }

    TileStyle Style(int id) => id >= 0 ? settings.Shortcuts[id].Appearance ?? settings.TileAppearance : settings.TileAppearance;

    float Heat(int id)
    {
        float target = id == hover ? 1 : 0;
        if (!transitions.TryGetValue(id, out var t)) return target;
        int ms = Style(id).HoverMs;
        float p = ms == 0 ? 1 : Math.Min(1, (Environment.TickCount64 - t.Start) / (float)ms);
        if (p == 1) transitions.Remove(id);
        else Animating = true;
        return t.From + (target - t.From) * p;
    }

    public bool Hover(int hit)
    {
        if (hit == hover) return false;
        if (hover != Empty) transitions[hover] = (Heat(hover), Environment.TickCount64);
        if (hit != Empty) transitions[hit] = (Heat(hit), Environment.TickCount64);
        hover = hit;
        return true;
    }

    public void Arrange(ClockSettings options, bool summoned, Size size, int dpi, int bottom)
    {
        boxes.Clear();
        automatic.Clear();
        settings = options;
        var shortcuts = settings.Shortcuts;
        if (!settings.Dashboard || (!summoned && settings.TilesOnSummonOnly))
        {
            Clear();
            return;
        }
        var style = settings.TileAppearance;
        float scale = Math.Min(dpi / 96f, Math.Min(size.Width / (4f * (style.Width + style.Gap)),
            (size.Height - Math.Min(bottom, size.Height / 3)) / (float)(style.Height + style.Bottom)));
        float step = (style.Width + style.Gap) * scale;
        int slots = Math.Max(4, (int)(size.Width / step));
        var remaining = Enumerable.Range(0, shortcuts.Count).Where(i => !settings.Placements.ContainsKey(Key(i))).ToList();
        bool add = !settings.Placements.ContainsKey(ShortcutTile.AddKey);
        bool paged = remaining.Count + (add ? 1 : 0) > slots;
        capacity = slots - (paged ? 2 : 0) - (add ? 1 : 0);
        page = Math.Clamp(page, 0, Math.Max(0, remaining.Count - 1) / capacity);
        int start = page * capacity;
        var row = remaining.Skip(start).Take(capacity).ToList();
        if (paged) row.Insert(0, Previous);
        if (add) row.Add(Add);
        if (paged) row.Add(Next);
        float x = (size.Width - row.Count * step + style.Gap * scale) / 2;
        float y = size.Height - Math.Min(bottom, size.Height / 3) - (style.Height + style.Bottom) * scale;
        foreach (int i in row)
        {
            automatic[i] = new(x, y, style.Width * scale, style.Height * scale);
            x += step;
        }
        // Keep custom tiles on every page, above automatic tiles, in stable list order.
        foreach (int i in Enumerable.Range(0, shortcuts.Count).Append(Add))
        {
            if (!settings.Placements.ContainsKey(Key(i))) continue;
            automatic[i] = new(0, 0, style.Width * scale, style.Height * scale);
        }
        foreach (var entry in automatic) boxes.Add(entry.Key, entry.Value);
        transitions.Clear();
        hover = Empty;
        Pressed = null;
        // Load once per visible target, never on a clock tick.
        var targets = automatic.Keys.Where(i => i >= 0).Select(IconKey).ToHashSet();
        foreach (var key in icons.Keys.Except(targets).ToArray())
        {
            icons[key].Dispose();
            icons.Remove(key);
        }
        foreach (var target in targets)
            if (!icons.ContainsKey(target)) icons.Add(target, LoadIcon(target.Target, target.Image));
    }

    static Bitmap LoadIcon(string target, string? image)
    {
        if (!string.IsNullOrWhiteSpace(image) && Path.IsPathFullyQualified(image) && File.Exists(image))
        {
            try
            {
                if (Path.GetExtension(image).Equals(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    using var custom = new Icon(image, 128, 128);
                    return custom.ToBitmap();
                }
                using var original = Image.FromFile(image);
                var resized = new Bitmap(256, 256);
                using var g = Graphics.FromImage(resized);
                float k = 256f / Math.Max(original.Width, original.Height);
                float w = original.Width * k, h = original.Height * k;
                g.DrawImage(original, (256 - w) / 2, (256 - h) / 2, w, h);
                return resized;
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or OutOfMemoryException
                or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException) { }
        }
        try
        {
            if (!ShortcutTile.Web(target) && !target.StartsWith(@"\\") && File.Exists(target))
            {
                using var icon = Icon.ExtractAssociatedIcon(target);
                if (icon != null) return icon.ToBitmap();
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException) { }
        return SystemIcons.Application.ToBitmap();
    }


    public void Draw(Graphics g, ClockRenderer? renderer = null, float ratio = 1, TileFrame frame = default)
    {
        Animating = false;
        if (automatic.Count == 0) return;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        int order = 0;
        foreach (var (id, native) in automatic)
        {
            var box = new RectangleF(native.X * ratio, native.Y * ratio, native.Width * ratio, native.Height * ratio);
            var key = Key(id);
            if (renderer != null && key.Length != 0)
            {
                float unit = renderer.UnitsToPixels;
                var origin = renderer.Origin;
                if (settings.Placements.TryGetValue(key, out var placement))
                {
                    var r = placement.Bounds();
                    box = new(origin.X + r.X * unit, origin.Y + r.Y * unit, r.Width * unit, r.Height * unit);
                }
                else renderer.Defaults[key] = new((box.X - origin.X) / unit, (box.Y - origin.Y) / unit, box.Width / unit, box.Height / unit);
            }
            float heat = Heat(id);
            var style = Style(id);
            float progress = frame.Tile(order++);
            float zoom = 1 + (heat * style.HoverZoom - (Pressed == id ? style.PressDepth : 0)
                - (1 - progress) * (frame.Motion?.Zoom ?? 0)) / 100;
            var visual = RectangleF.Inflate(box, box.Width * (zoom - 1) / 2, box.Height * (zoom - 1) / 2);
            boxes[id] = progress <= 0 ? RectangleF.Empty : box;
            string label = id switch { Add => "Add", Previous => "Back", Next => "Next", _ => settings.Shortcuts[id].Name };
            TilePainter.Draw(g, visual, style, id, label, id >= 0 ? icons[IconKey(id)] : null, heat, progress);
        }
        g.Restore(state);
    }

    public void Clear()
    {
        automatic.Clear(); boxes.Clear(); transitions.Clear(); hover = Empty;
        foreach (var bitmap in icons.Values) bitmap.Dispose();
        icons.Clear();
    }
}
