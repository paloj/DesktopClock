namespace DesktopClock;

sealed partial class PlacementForm
{
    // History retains placement dictionaries, widget text and shortcut lists.
    // Keep an editing session bounded even if the editor is left open all day.
    internal const int HistoryLimit = 128;
    readonly LinkedList<ClockSettings> undo = new(), redo = new();
    Button editWidget = null!, duplicateWidget = null!, undoButton = null!, redoButton = null!;
    bool restoring;

    internal void RefreshData() => surface.Invalidate();

    Widget? SelectedWidget() => parts.SelectedIndex < 0 ? null : Draft.Widgets.FirstOrDefault(w => w.Key == Key);
    ShortcutTile? SelectedTile() => parts.SelectedIndex < 0 ? null : Draft.Shortcuts.FirstOrDefault(t => t.Key == Key);

    void SetTileStyle(ShortcutTile tile, TileStyle? style)
    {
        Remember();
        Draft = Draft with { Shortcuts = Draft.Shortcuts.Select(t =>
            t.Id == tile.Id ? t with { Appearance = style } : t).ToList() };
        RefreshPreview();
    }

    void BuildToolbar()
    {
        Studio.Label(this, "Layout editor", 16, 13, 157, 34, true);
        Studio.Button(this, "+ Text", 174, 11, 80, () => EditWidget(new Widget()), true);
        Studio.Button(this, "+ File", 260, 11, 80, () => EditWidget(new Widget
            { Kind = WidgetKind.Auto, Template = "{value}", Row = 0 }));
        editWidget = Studio.Button(this, "Edit widget", 348, 11, 105, () =>
        {
            if (SelectedWidget() is { } w) EditWidget(w);
            else if (SelectedTile() is { } tile)
            {
                using var editor = new TileStyleEditor(tile.Appearance ?? Draft.TileAppearance, Draft.SummonAnimation, true);
                if (editor.ShowDialog(this) == DialogResult.OK) SetTileStyle(tile, editor.Style);
            }
        });
        duplicateWidget = Studio.Button(this, "Duplicate", 459, 11, 99, () =>
        {
            if (SelectedWidget() is not { } w) return;
            Remember();
            var copy = w with { Id = Guid.NewGuid(), Name = w.Name + " copy" };
            var box = CurrentBox(Key);
            var offset = new Placement(box.Left + 8, box.Top + 8, box.Right + 8, box.Bottom + 8, box.Scale);
            Draft = Draft with { Widgets = [.. Draft.Widgets, copy],
                Placements = new(Draft.Placements) { [copy.Key] = offset.Valid ? offset : box } };
            ReloadParts(copy.Key);
        });
        undoButton = Studio.Button(this, "Undo", 594, 11, 74, () => Restore(undo, redo));
        redoButton = Studio.Button(this, "Redo", 674, 11, 74, () => Restore(redo, undo));
        undoButton.Anchor = redoButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        parts.DrawMode = DrawMode.OwnerDrawFixed;
        parts.ItemHeight = 18;
        parts.BorderStyle = BorderStyle.FixedSingle;
        parts.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var key = (string)parts.Items[e.Index]!;
            var widget = Draft.Widgets.FirstOrDefault(w => w.Key == key);
            var tile = Draft.Shortcuts.FirstOrDefault(t => t.Key == key);
            var task = Draft.TaskPanels.FirstOrDefault(p => p.Key == key);
            string title = task != null ? "▤  " + task.Title : key == ShortcutTile.AddKey ? "＋  Add shortcut" : tile != null ? "▣  " + tile.Name :
                widget == null ? key : "◆  " + widget.Name;
            bool selected = e.State.HasFlag(DrawItemState.Selected);
            using var brush = new SolidBrush(selected ? Studio.Accent : Color.White);
            e.Graphics.FillRectangle(brush, e.Bounds);
            var bounds = e.Bounds;
            bounds.X += 7;
            bounds.Width -= 12;
            TextRenderer.DrawText(e.Graphics, title, parts.Font, bounds,
                selected ? Color.White : widget == null ? Studio.Ink : Studio.Accent,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
        parts.DoubleClick += (_, _) => editWidget.PerformClick();
        EnableLayerMenu();
        surface.MouseDoubleClick += (_, e) =>
        {
            if (Hit(e.Location).Name != null) { surface.Capture = false; editWidget.PerformClick(); }
        };
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyData == (Keys.Control | Keys.Z)) undoButton.PerformClick();
            else if (e.KeyData == (Keys.Control | Keys.Y)) redoButton.PerformClick();
            else if (e.KeyData == (Keys.Control | Keys.D)) duplicateWidget.PerformClick();
            else return;
            e.SuppressKeyPress = true;
        };
        SyncToolbar();
    }

    void EnableLayerMenu()
    {
        var commands = new ContextMenuStrip();
        parts.ContextMenuStrip = surface.ContextMenuStrip = commands;
        FormClosed += (_, _) => commands.Dispose();
        parts.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            int i = parts.IndexFromPoint(e.Location);
            if (i >= 0) parts.SelectedIndex = i;
        };
        surface.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && Hit(e.Location).Name is string key)
                parts.SelectedItem = key;
        };
        var align = new ToolStripMenuItem("Align to display");
        commands.Items.Add(align);
        foreach (var (title, x, y) in new (string, float?, float?)[]
        {
            ("Left", 0, null), ("Center horizontally", .5f, null), ("Right", 1, null),
            ("Top", null, 0), ("Center vertically", null, .5f), ("Bottom", null, 1),
            ("Center both", .5f, .5f)
        })
            align.DropDownItems.Add(title, null, (_, _) =>
            {
                var p = CurrentBox(Key);
                var box = Pixels(Key);
                float dx = x.HasValue ? ((surface.Width - box.Width) * x.Value - box.Left) / renderer.UnitsToPixels : 0;
                float dy = y.HasValue ? ((surface.Height - box.Height) * y.Value - box.Top) / renderer.UnitsToPixels : 0;
                var target = new Placement(p.Left + dx, p.Top + dy, p.Right + dx, p.Bottom + dy, p.Scale);
                if (!target.Valid) return;
                Remember();
                Draft = Draft with { Placements = new(Draft.Placements) { [Key] = target } };
                LoadElement();
                RefreshPreview();
            });
        commands.Items.Add(new ToolStripSeparator());
        commands.Items.Add("Edit widget…", null, (_, _) => editWidget.PerformClick());
        commands.Items.Add("Duplicate widget", null, (_, _) => duplicateWidget.PerformClick());
        commands.Items.Add("Bring to front", null, (_, _) => Arrange(true));
        commands.Items.Add("Send behind other widgets", null, (_, _) => Arrange(false));
        commands.Items.Add("Remove widget", null, (_, _) => Arrange(null));
        var customize = commands.Items.Add("Tile appearance…", null, (_, _) => editWidget.PerformClick());
        var inherit = commands.Items.Add("Use global appearance", null, (_, _) =>
        {
            if (SelectedTile() is { } tile) SetTileStyle(tile, null);
        });
        commands.Opening += (_, _) =>
        {
            for (int i = 1; i < commands.Items.Count; i++) commands.Items[i].Visible = SelectedWidget() != null;
            customize.Visible = SelectedTile() != null;
            inherit.Visible = SelectedTile()?.Appearance != null;
        };
    }

    void Arrange(bool? front)
    {
        if (SelectedWidget() is not { } selected) return;
        Remember();
        var layers = Draft.Widgets.Where(w => w.Id != selected.Id).ToList();
        if (front.HasValue) layers.Insert(front.Value ? layers.Count : 0, selected);
        var boxes = new Dictionary<string, Placement>(Draft.Placements);
        if (!front.HasValue) boxes.Remove(selected.Key);
        // Freeze automatic positions so a layer order change doesn't move widgets.
        foreach (var w in layers.Where(w => w.Enabled))
            boxes.TryAdd(w.Key, CurrentBox(w.Key));
        Draft = Draft with { Widgets = layers, Placements = boxes };
        ReloadParts(front.HasValue ? selected.Key : null);
    }

    void PopulateParts(string? key)
    {
        parts.BeginUpdate();
        parts.Items.Clear();
        foreach (string part in Placement.Names)
            if (renderer.Defaults.ContainsKey(part)) parts.Items.Add(part);
        foreach (var w in Draft.Widgets.Where(w => w.Enabled)) parts.Items.Add(w.Key);
        foreach (var p in Draft.TaskPanels.Where(p => p.Enabled)) parts.Items.Add(p.Key);
        if (Draft.Dashboard)
        {
            foreach (var tile in Draft.Shortcuts) parts.Items.Add(tile.Key);
            parts.Items.Add(ShortcutTile.AddKey);
        }
        parts.SelectedIndex = key == null ? 0 : Math.Max(0, parts.Items.IndexOf(key));
        parts.EndUpdate();
    }

    void EditWidget(Widget original)
    {
        using var editor = new WidgetEditor(original, Draft);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        Remember();
        var widgets = Draft.Widgets.ToList();
        int i = widgets.FindIndex(w => w.Id == original.Id);
        if (i < 0) widgets.Add(editor.Draft); else widgets[i] = editor.Draft;
        Draft = Draft with { Widgets = widgets };
        ReloadParts(editor.Draft.Key);
    }

    void ReloadParts(string? selected)
    {
        parts.SelectedIndex = -1;
        RefreshPreview();
        PopulateParts(selected);
    }

    void SyncToolbar()
    {
        duplicateWidget.Enabled = SelectedWidget() != null;
        editWidget.Text = SelectedTile() == null ? "Edit widget" : "Tile style";
        editWidget.Enabled = duplicateWidget.Enabled || SelectedTile() != null;
        undoButton.Enabled = undo.Count > 0;
        redoButton.Enabled = redo.Count > 0;
    }

    void Remember()
    {
        if (restoring) return;
        undo.AddLast(Draft);
        if (undo.Count > HistoryLimit) undo.RemoveFirst();
        redo.Clear();
        SyncToolbar();
    }

    void Restore(LinkedList<ClockSettings> from, LinkedList<ClockSettings> to)
    {
        if (from.Last == null) return;
        var previous = from.Last.Value;
        from.RemoveLast();
        string selected = Key;
        to.AddLast(Draft);
        restoring = true;
        Draft = previous with { SnapToGrid = Draft.SnapToGrid, GridSize = Draft.GridSize };
        global.Value = Draft.GlobalScale;
        restoring = false;
        ReloadParts(selected);
    }
}
