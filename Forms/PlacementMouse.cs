namespace DesktopClock;

sealed partial class PlacementForm
{
    [Flags]
    enum Edge { Move = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }

    sealed record Drag(Point Start, Placement Original, Edge Edges, float PixelsPerUnit)
    {
        public bool Started { get; set; }
    }
    Drag? drag;

    Placement CurrentBox(string key) => Draft.Placements.TryGetValue(key, out var custom)
        ? custom : Placement.From(renderer.Defaults[key]);

    RectangleF Pixels(string key)
    {
        var box = CurrentBox(key).Bounds();
        float k = renderer.UnitsToPixels;
        return new(renderer.Origin.X + box.X * k, renderer.Origin.Y + box.Y * k, box.Width * k, box.Height * k);
    }

    IEnumerable<(Edge Edge, RectangleF Target)> Handles(RectangleF box)
    {
        float size = LogicalToDeviceUnits(7);
        float cx = box.Left + box.Width / 2, cy = box.Top + box.Height / 2;
        // Leave room to grab the center of small separators and labels.
        float dx = Math.Max(size * 1.5f, box.Width / 2);
        float dy = Math.Max(size * 1.5f, box.Height / 2);
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        {
            if (x == 0 && y == 0) continue;
            Edge edge = x < 0 ? Edge.Left : x > 0 ? Edge.Right : Edge.Move;
            edge |= y < 0 ? Edge.Top : y > 0 ? Edge.Bottom : Edge.Move;
            yield return (edge, new RectangleF(cx + x * dx - size / 2, cy + y * dy - size / 2, size, size));
        }
    }

    void DrawGuides(Graphics g)
    {
        if (renderer.UnitsToPixels <= 0) return;
        if (Draft.SnapToGrid)
        {
            float spacing = Draft.GridSize * renderer.UnitsToPixels;
            // Hide minor lines when zoomed out. Snapping still uses every grid point.
            spacing *= MathF.Ceiling(5 / spacing);
            using var grid = new Pen(Color.FromArgb(80, 110, 178, 215));
            for (float x = renderer.Origin.X % spacing; x < surface.Width; x += spacing)
                g.DrawLine(grid, x, 0, x, surface.Height);
            for (float y = renderer.Origin.Y % spacing; y < surface.Height; y += spacing)
                g.DrawLine(grid, 0, y, surface.Width, y);
        }
        if (parts.SelectedIndex < 0 || (Key.StartsWith("tile:") && !tiles.Visible(Key))) return;
        var box = Pixels(Key);
        using var outline = new Pen(Color.DeepSkyBlue, LogicalToDeviceUnits(2));
        g.DrawRectangle(outline, box);
        foreach (var (_, handle) in Handles(box))
        {
            g.FillRectangle(Brushes.DeepSkyBlue, handle);
            g.DrawRectangle(Pens.White, handle);
        }
    }

    (string? Name, Edge Edges) Hit(Point point)
    {
        if (parts.SelectedIndex < 0) return (null, Edge.Move);
        var selected = Pixels(Key);
        foreach (var (edge, handle) in Handles(selected))
            if (RectangleF.Inflate(handle, 2, 2).Contains(point)) return (Key, edge);
        // Match dashboard stacking even when a tile overlaps a clock digit.
        int tile = tiles.Hit(point);
        if (tile >= 0 || tile == TileStrip.Add) return (tiles.Key(tile), Edge.Move);
        if (selected.Contains(point)) return (Key, Edge.Move);
        for (int i = parts.Items.Count - 1; i >= 0; i--)
        {
            string key = (string)parts.Items[i]!;
            if (key.StartsWith("tile:") && !tiles.Visible(key)) continue;
            if (Pixels(key).Contains(point)) return (key, Edge.Move);
        }
        return (null, Edge.Move);
    }

    void EnableDragging()
    {
        surface.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            var (key, edges) = Hit(e.Location);
            if (key == null) return;
            parts.SelectedItem = key;
            drag = new(e.Location, CurrentBox(key), edges, renderer.UnitsToPixels);
            surface.Capture = true;
        };
        surface.MouseCaptureChanged += (_, _) => { if (!surface.Capture) drag = null; };
        surface.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            drag = null;
            surface.Capture = false;
        };
        surface.MouseMove += (_, e) =>
        {
            if (drag != null)
            {
                UpdateDrag(drag, e.Location);
                return;
            }
            var (key, edges) = Hit(e.Location);
            surface.Cursor = edges switch
            {
                Edge.Move => key == null ? Cursors.Default : Cursors.SizeAll,
                Edge.Left or Edge.Right => Cursors.SizeWE,
                Edge.Top or Edge.Bottom => Cursors.SizeNS,
                (Edge.Left | Edge.Top) or (Edge.Right | Edge.Bottom) => Cursors.SizeNWSE,
                _ => Cursors.SizeNESW
            };
        };
    }

    void UpdateDrag(Drag start, Point point)
    {
        if (!start.Started && Math.Abs(point.X - start.Start.X) < 2 && Math.Abs(point.Y - start.Start.Y) < 2)
            return;
        float dx = (point.X - start.Start.X) / start.PixelsPerUnit;
        float dy = (point.Y - start.Start.Y) / start.PixelsPerUnit;
        bool snap = Draft.SnapToGrid && !ModifierKeys.HasFlag(Keys.Control);
        float Align(float value) => snap
            ? MathF.Round(value / Draft.GridSize, MidpointRounding.AwayFromZero) * Draft.GridSize : value;
        var box = start.Original.Bounds();
        float left = box.Left, right = box.Right, top = box.Top, bottom = box.Bottom;
        var edges = start.Edges;
        if (edges == Edge.Move)
        {
            left = Align(left + dx);
            top = Align(top + dy);
            right = left + box.Width;
            bottom = top + box.Height;
        }
        else
        {
            if (edges.HasFlag(Edge.Left)) left = Align(left + dx);
            if (edges.HasFlag(Edge.Right)) right = Align(right + dx);
            if (edges.HasFlag(Edge.Top)) top = Align(top + dy);
            if (edges.HasFlag(Edge.Bottom)) bottom = Align(bottom + dy);
        }

        // Convert visible edges back to the unscaled numeric box, preserving element zoom.
        int scale = start.Original.Scale;
        float w = (right - left) * 100 / scale, h = (bottom - top) * 100 / scale;
        var updated = new Placement((left + right - w) / 2, (top + bottom - h) / 2,
            (left + right + w) / 2, (top + bottom + h) / 2, scale);
        if (!updated.Valid || updated == CurrentBox(Key)) return;
        if (!start.Started) Remember();
        start.Started = true;
        Draft = Draft with { Placements = new(Draft.Placements) { [Key] = updated } };
        LoadElement();
        RefreshPreview();
    }
}
