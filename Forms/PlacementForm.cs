namespace DesktopClock;

sealed partial class ClockApplicationContext
{
    void OpenPlacement(Form owner)
    {
        var display = DisplayService.Resolve(screens, settings);
        using var editor = new PlacementForm(settings, display?.Bounds.Size ?? new Size(16, 9),
            draft => clock.Apply(draft, DisplayService.Resolve(screens, draft)));
        if (editor.ShowDialog(owner) == DialogResult.OK)
            Change(s =>
            {
                s.Placements = editor.Draft.Placements;
                s.GlobalScale = editor.Draft.GlobalScale;
                s.SnapToGrid = editor.Draft.SnapToGrid;
                s.GridSize = editor.Draft.GridSize;
            });
        else Apply();
    }
}

sealed partial class PlacementForm : Form
{
    internal ClockSettings Draft { get; private set; }
    readonly Action<ClockSettings> previewClock;
    readonly ClockRenderer renderer = new();
    readonly Panel surface = new BufferedPanel();
    readonly ListBox parts = new();
    readonly NumericUpDown[] coordinates = new NumericUpDown[5];
    readonly NumericUpDown global;
    readonly TrackBar zoom = new();
    readonly Label message = new() { AutoSize = true, Location = new(238, 520) };
    readonly Button done;
    readonly System.Windows.Forms.Timer timer = new();
    bool loading;
    string Key => (string)parts.SelectedItem!;

    public PlacementForm(ClockSettings options, Size display, Action<ClockSettings> previewClock)
    {
        Draft = options with { };
        this.previewClock = previewClock;
        Text = "Advanced placement";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new(764, 620);
        AutoScroll = true;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimumSize = Size;
        TopMost = options.TopMost;

        void Caption(string label, int x, int y) => Controls.Add(new Label {
            Text = label, Location = new(x, y), AutoSize = true });
        Button ActionButton(string label, int x, int y, int width, Action action)
        {
            var button = new Button { Text = label, Bounds = new(x, y, width, 32) };
            button.Click += (_, _) => action();
            Controls.Add(button);
            return button;
        }
        NumericUpDown Number(string name, int x, int y, bool scale)
        {
            var number = new NumericUpDown { AccessibleName = name, Bounds = new(x, y, 100, 26),
                DecimalPlaces = scale ? 0 : 1, Minimum = scale ? 1 : -5000, Maximum = scale ? 1000 : 5000 };
            Controls.Add(number);
            return number;
        }

        var backdrop = new Panel { Bounds = new(16, 12, 732, 248), BackColor = Color.FromArgb(43, 46, 51) };
        backdrop.Controls.Add(surface);
        Controls.Add(backdrop);
        void FitPreview()
        {
            var area = backdrop.ClientSize;
            if (area.Width <= 0 || area.Height <= 0) return;
            double ratio = Math.Min((double)area.Width / display.Width, (double)area.Height / display.Height);
            int width = Math.Max(1, (int)Math.Round(display.Width * ratio));
            int height = Math.Max(1, (int)Math.Round(display.Height * ratio));
            surface.SetBounds((area.Width - width) / 2, (area.Height - height) / 2, width, height);
        }
        backdrop.ClientSizeChanged += (_, _) => FitPreview();
        FitPreview();
        surface.Paint += (_, e) =>
        {
            var now = DateTime.Now;
            renderer.Draw(e.Graphics, surface.ClientSize, Draft, now);
            DrawGuides(e.Graphics);
            timer.Interval = ClockMotion.At(now, Draft).NextDelay;
            timer.Start();
        };
        timer.Tick += (_, _) => { timer.Stop(); surface.Invalidate(); };

        Caption("Global scale (%)", 16, 276);
        global = Number("Global scale", 132, 272, true);
        zoom.AccessibleName = "Global scale slider";
        zoom.Minimum = 1;
        zoom.Maximum = 1000;
        zoom.TickStyle = TickStyle.None;
        zoom.AutoSize = false;
        zoom.Bounds = new(244, 272, 380, 30);
        Controls.Add(zoom);
        global.Value = zoom.Value = options.GlobalScale;
        zoom.ValueChanged += (_, _) => global.Value = zoom.Value;
        global.ValueChanged += (_, _) =>
        {
            zoom.Value = (int)global.Value;
            Draft = Draft with { GlobalScale = zoom.Value };
            RefreshPreview();
        };
        ActionButton("100%", 636, 270, 112, () => global.Value = 100);
        var snap = new CheckBox { Text = "Snap to grid", Location = new(16, 309), AutoSize = true, Checked = Draft.SnapToGrid };
        Controls.Add(snap);
        Caption("Grid size", 132, 310);
        var grid = Number("Grid size", 196, 306, true);
        grid.Maximum = 100;
        grid.Width = 68;
        grid.Value = Draft.GridSize;
        Caption("units    ·    Hold Ctrl to bypass snapping while dragging.", 274, 310);
        snap.CheckedChanged += (_, _) =>
        {
            Draft = Draft with { SnapToGrid = snap.Checked };
            surface.Invalidate();
        };
        grid.ValueChanged += (_, _) =>
        {
            Draft = Draft with { GridSize = (int)grid.Value };
            surface.Invalidate();
        };
        EnableDragging();
        parts.Bounds = new(16, 342, 208, 206);
        parts.IntegralHeight = false;
        Controls.Add(parts);
        Caption("Top left", 238, 350);
        Caption("Bottom right", 238, 392);
        Caption("Scale (%)", 238, 434);
        for (int i = 0; i < 5; i++)
        {
            int y = 346 + 42 * (i / 2);
            int x = 362 + 150 * (i % 2);
            if (i < 4) Caption(i % 2 == 0 ? "X" : "Y", x - 20, y + 4);
            var name = new[] { "Left", "Top", "Right", "Bottom", "Element scale" }[i];
            coordinates[i] = Number(name, x, y, i == 4);
            coordinates[i].ValueChanged += (_, _) => Edit();
        }
        ActionButton("Reset element", 626, 345, 122, () =>
        {
            var copy = new Dictionary<string, Placement>(Draft.Placements);
            copy.Remove(Key);
            Draft = Draft with { Placements = copy };
            LoadElement();
            RefreshPreview();
        });
        ActionButton("←", 494, 430, 42, () => MoveBy(-1, 0));
        ActionButton("→", 540, 430, 42, () => MoveBy(1, 0));
        ActionButton("↑", 586, 430, 42, () => MoveBy(0, -1));
        ActionButton("↓", 632, 430, 42, () => MoveBy(0, 1));
        Caption("Origin is the first hour digit’s top left. A standard digit is 70 × 100 units.", 238, 474);
        Caption("X increases rightward and Y downward. Scale is relative to the box center.", 238, 496);
        Controls.Add(message);
        ActionButton("Reset all positions and zoom", 16, 572, 208, () =>
        {
            Draft = Draft with { Placements = new(), GlobalScale = 100 };
            global.Value = 100;
            LoadElement();
            RefreshPreview();
        });
        CancelButton = ActionButton("Cancel", 506, 572, 110, () => DialogResult = DialogResult.Cancel);
        done = ActionButton("Apply", 626, 572, 122, () => DialogResult = DialogResult.OK);
        AcceptButton = done;
        // Keep the controls centered below the preview as the window grows.
        foreach (Control control in Controls)
            control.Anchor = control == backdrop
                ? AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
                : AnchorStyles.Bottom;
        parts.SelectedIndexChanged += (_, _) => LoadElement();
        Shown += (_, _) =>
        {
            FitPreview();
            surface.Refresh();
            foreach (string key in Placement.Names)
                if (renderer.Defaults.ContainsKey(key)) parts.Items.Add(key);
            parts.SelectedIndex = 0;
        };
    }

    void LoadElement()
    {
        if (parts.SelectedIndex < 0) return;
        loading = true;
        var p = Draft.Placements.TryGetValue(Key, out var custom) ? custom : Placement.From(renderer.Defaults[Key]);
        float[] values = [p.Left, p.Top, p.Right, p.Bottom, p.Scale];
        for (int i = 0; i < values.Length; i++) coordinates[i].Value = Math.Round((decimal)values[i], 1);
        loading = false;
        ValidateBox(true);
        surface.Invalidate();
    }

    void MoveBy(int dx, int dy)
    {
        loading = true;
        for (int i = 0; i < 4; i++)
            coordinates[i].Value = Math.Clamp(coordinates[i].Value + (i % 2 == 0 ? dx : dy), -5000, 5000);
        loading = false;
        Edit();
    }

    void ValidateBox(bool valid)
    {
        done.Enabled = valid;
        message.ForeColor = valid ? SystemColors.GrayText : Color.Firebrick;
        message.Text = valid ? "Drag an element to move it. Drag a blue handle to resize it."
            : "Right must exceed left and bottom must exceed top.";
    }

    void Edit()
    {
        if (loading || parts.SelectedIndex < 0) return;
        float Read(int i) => (float)coordinates[i].Value;
        var box = new Placement(Read(0), Read(1), Read(2), Read(3), (int)Read(4));
        ValidateBox(box.Valid);
        if (!box.Valid) return;
        Draft = Draft with { Placements = new(Draft.Placements) { [Key] = box } };
        RefreshPreview();
    }

    void RefreshPreview()
    {
        surface.Refresh();
        previewClock(Draft);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); renderer.Dispose(); }
        base.Dispose(disposing);
    }

    sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }
}
