namespace DesktopClock;

static class Studio
{
    internal static readonly Color Ink = Color.FromArgb(25, 38, 57);
    internal static readonly Color Accent = Color.FromArgb(15, 103, 172);
    internal static readonly Color Muted = Color.FromArgb(75, 96, 116);
    internal static readonly Color Mist = Color.FromArgb(241, 245, 249);

    public static Button Button(Control parent, string title, int x, int y, int width, Action action, bool primary = false)
    {
        var b = new Button { Bounds = new(x,y,width,34), Text = title, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Ink, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(192, 206, 220);
        b.Click += (_, _) => action();
        parent.Controls.Add(b);
        return b;
    }

    public static Label Label(Control parent, string text, int x, int y, int width, int height = 22, bool heading = false)
    {
        var label = new Label { Text = text, Bounds = new(x,y,width,height), ForeColor = heading ? Ink : Muted,
            UseMnemonic = false, AutoEllipsis = true };
        if (heading)
        {
            var headingFont = new Font("Segoe UI", 13, FontStyle.Bold);
            label.Font = headingFont;
            label.Disposed += (_, _) => headingFont.Dispose();
        }
        parent.Controls.Add(label);
        return label;
    }

    public static void Dialog(Form form, string title, int width, int height)
    {
        form.Text = title;
        var dialogFont = new Font("Segoe UI", 9);
        form.Font = dialogFont;
        form.Disposed += (_, _) => dialogFont.Dispose();
        form.StartPosition = FormStartPosition.CenterParent;
        form.AutoScaleDimensions = new SizeF(96,96);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.BackColor = Mist;
        form.ForeColor = Ink;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        form.AutoScroll = true;
        form.MaximizeBox = false;
        form.MinimizeBox = false;
        form.ClientSize = new(width,height);
    }
}

sealed class WidgetEditor : Form
{
    internal Widget Draft { get; }
    readonly ClockSettings clock;
    readonly System.Windows.Forms.Timer debounce = new() { Interval = 240 };
    readonly Panel preview = new PreviewPanel { Bounds = new(20, 52, 760, 104) };
    readonly Label status;
    readonly TextBox name, path, template;
    readonly ComboBox kind, delimiter;
    readonly NumericUpDown row;
    readonly WidgetRenderer paint = new();
    int revision;

    internal WidgetEditor(Widget original, ClockSettings settings)
    {
        Draft = original with { };
        clock = settings;
        Studio.Dialog(this, "Widget editor", 800, 678);
        Studio.Label(this, "Widget editor", 20, 14, 320, 32, true);
        Studio.Label(this, "PREVIEW   /   210 × 28 clock units", 543, 22, 240);
        Controls.Add(preview);
        preview.BackColor = ColorTranslator.FromHtml(settings.Background);
        preview.Paint += (_, e) =>
        {
            float k = Math.Min(preview.Width / 210f, preview.Height / 28f);
            e.Graphics.TranslateTransform((preview.Width - k * 210) / 2, (preview.Height - k * 28) / 2);
            e.Graphics.ScaleTransform(k,k);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            paint.Draw(e.Graphics, Draft, new(0,0,210,28), clock);
        };
        status = Studio.Label(this, "", 20, 162, 760, 34);
        Studio.Label(this, "Content", 20, 199, 300, 30, true);
        Studio.Label(this, "Appearance", 442, 199, 300, 30, true);

        TextBox Input(string title, string initial, int x, int y, int width, Action<string> write, int height = 26)
        {
            Studio.Label(this, title, x, y, width);
            var box = new TextBox { AccessibleName = title, Multiline = height > 26,
                Bounds = new(x, y + 21, width, height), Text = initial, MaxLength = 4096,
                ScrollBars = height > 26 ? ScrollBars.Vertical : ScrollBars.None };
            box.TextChanged += (_, _) => { write(box.Text); Schedule(); };
            Controls.Add(box);
            return box;
        }
        ComboBox Pick(string title, string[] items, int selected, int x, int y, int width, Action<int> write)
        {
            Studio.Label(this, title, x, y, width);
            var box = new ComboBox { AccessibleName = title, Bounds = new(x, y + 21, width, 26),
                DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(items);
            box.SelectedIndex = selected;
            box.SelectedIndexChanged += (_, _) => { write(box.SelectedIndex); Schedule(); };
            Controls.Add(box);
            return box;
        }
        NumericUpDown Number(string title, int value, int min, int max, int x, int y, int width, Action<int> write)
        {
            Studio.Label(this, title, x, y, width);
            var number = new NumericUpDown { AccessibleName = title, Bounds = new(x, y + 21, width, 26),
                Minimum = min, Maximum = max, Value = value };
            number.ValueChanged += (_, _) => { write((int)number.Value); Schedule(); };
            Controls.Add(number);
            return number;
        }
        CheckBox Check(string title, bool value, int x, int y, Action<bool> write)
        {
            var check = new CheckBox { Text = title, Location = new(x,y), AutoSize = true, Checked = value };
            check.CheckedChanged += (_, _) => { write(check.Checked); Schedule(); };
            Controls.Add(check);
            return check;
        }

        name = Input("Name", Draft.Name, 20, 234, 213, v => Draft.Name = v);
        kind = Pick("Source", ["Static text", "Auto • file", "TXT", "JSON", "CSV"], (int)Draft.Kind,
            246, 234, 164, v => Draft.Kind = (WidgetKind)v);
        path = Input("Local file", Draft.File, 20, 290, 300, v => Draft.File = v);
        Studio.Button(this, "Browse…", 326, 305, 84, () =>
        {
            using var file = new OpenFileDialog { Filter = "Data files|*.txt;*.json;*.csv;*.tsv;*.log|All files|*.*" };
            if (file.ShowDialog(this) != DialogResult.OK) return;
            if (kind.SelectedIndex == 0) kind.SelectedIndex = 1;
            path.Text = file.FileName;
            if (Path.GetExtension(file.FileName).Equals(".tsv", StringComparison.OrdinalIgnoreCase)) delimiter!.SelectedIndex = 2;
        });
        template = Input("Text or display template", Draft.Template, 20, 346, 390, v => Draft.Template = v, 80);
        var insert = new LinkLabel { Text = "Insert field…", AutoSize = true, Location = new(321, 344) };
        Controls.Add(insert);
        insert.BringToFront();
        insert.LinkClicked += async (_, _) =>
        {
            var copy = Draft with { };
            try
            {
                var fields = await Task.Run(() => WidgetData.Fields(copy));
                if (IsDisposed || copy.File != Draft.File) return;
                var menu = new ContextMenuStrip();
                foreach (string field in fields)
                    menu.Items.Add(field.Replace("&", "&&"), null, (_, _) =>
                    {
                        if (template.Text == "{value}") template.SelectAll();
                        template.SelectedText = "{" + field + "}";
                        template.Focus();
                    });
                if (fields.Count == 0) menu.Items.Add("No fields found").Enabled = false;
                menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
                menu.Show(insert, 0, insert.Height);
            }
            catch (Exception ex) { if (!IsDisposed) status.Text = ex.Message; }
        };
        var help = Studio.Label(this, "", 20, 454, 390, 52);
        row = Number("Line / row", Draft.Row, -1, 100000, 20, 508, 110, v => Draft.Row = v);
        string[] separators = [",", ";", "\t", "|"];
        delimiter = Pick("Delimiter", ["Comma", "Semicolon", "Tab", "Pipe"], Array.IndexOf(separators, Draft.Delimiter),
            144, 508, 126, v => Draft.Delimiter = separators[v]);
        var fallback = Input("Fallback", Draft.Fallback, 282, 508, 128, v => Draft.Fallback = v);
        void SourceFields()
        {
            bool file = Draft.Kind != WidgetKind.Static;
            var mode = WidgetData.Format(Draft);
            path.Enabled = fallback.Enabled = file;
            delimiter.Enabled = mode == WidgetKind.Csv;
            insert.Visible = mode is WidgetKind.Json or WidgetKind.Csv;
            row.Enabled = mode is WidgetKind.Text or WidgetKind.Csv;
            help.Text = mode switch
            {
                WidgetKind.Static => "Type any text, including line breaks. No file is needed.",
                WidgetKind.Json => "Use CPU {cpu.temp:0.0} °C or {items.0.title} for the first item. Use {$} for the root.",
                WidgetKind.Csv => "Use {Price} or {2} for column two. Row 1 follows the header. Use −1 for the last row.",
                _ => "Insert {value} for the file text. Line 0 shows all lines, −1 shows the last, and 1 shows the first."
            };
        }
        kind.SelectedIndexChanged += (_, _) =>
        {
            if (kind.SelectedIndex != 0 && (template.Text == "Hello, world!" || template.Text.Length == 0))
                template.Text = "{value}";
            if (Draft.Kind == WidgetKind.Text || Draft.Kind == WidgetKind.Auto) row.Value = 0;
            SourceFields();
        };
        path.TextChanged += (_, _) => SourceFields();
        SourceFields();
        var fonts = new List<string> { Draft.Font };
        foreach (var family in FontFamily.Families)
        {
            using (family) if (family.Name != Draft.Font && !family.Name.StartsWith('@')) fonts.Add(family.Name);
        }
        Pick("Font", fonts.ToArray(), 0, 442, 234, 226, i => Draft.Font = fonts[i]);
        Number("Size", Draft.Size, 1, 200, 680, 234, 100, v => Draft.Size = v);
        Check("Bold", Draft.Bold, 442, 296, v => Draft.Bold = v);
        Check("Italic", Draft.Italic, 527, 296, v => Draft.Italic = v);
        Check("Shrink to fit", Draft.Fit, 618, 296, v => Draft.Fit = v);
        Pick("Alignment", ["Left", "Center", "Right"], Draft.Alignment, 442, 333, 154, i => Draft.Alignment = i);
        Number("Padding", Draft.Padding, 0, 50, 612, 333, 85, v => Draft.Padding = v);
        Number("Glow %", Draft.Glow, 0, 100, 710, 333, 70, v => Draft.Glow = v);
        var match = Check("Follow clock color and brightness", Draft.MatchClock, 442, 394, v => Draft.MatchClock = v);
        Button ColorButton(bool text, int y)
        {
            string Hex() => text ? Draft.Color : Draft.PanelColor;
            var button = Studio.Button(this, "", 442, y, 191, () =>
            {
                using var dialog = new ColorDialog { FullOpen = true, Color = ColorTranslator.FromHtml(Hex()) };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string hex = $"#{dialog.Color.ToArgb() & 0xFFFFFF:X6}";
                if (text) { Draft.Color = hex; match.Checked = false; } else Draft.PanelColor = hex;
                Schedule();
            });
            button.Paint += (_, e) =>
            {
                using var swatch = new SolidBrush(ColorTranslator.FromHtml(Hex()));
                e.Graphics.FillRectangle(swatch, 10, 9, 15, 15);
                TextRenderer.DrawText(e.Graphics, (text ? "Text  " : "Panel  ") + Hex(), Font,
                    new Point(35, 7), Studio.Ink);
            };
            button.Click += (_, _) => button.Invalidate();
            return button;
        }
        ColorButton(true, 437);
        ColorButton(false, 506);
        Number("Text opacity %", Draft.Opacity, 0, 100, 650, 422, 130, v => Draft.Opacity = v);
        Number("Panel opacity %", Draft.PanelOpacity, 0, 100, 650, 491, 130, v => Draft.PanelOpacity = v);
        Check("Enabled", Draft.Enabled, 20, 584, v => Draft.Enabled = v);
        Studio.Button(this, "Refresh preview", 20, 626, 146, RefreshText);
        ClockHelp.Attach(this, "Widget editor", 450, 626);
        CancelButton = Studio.Button(this, "Cancel", 546, 626, 102, () => DialogResult = DialogResult.Cancel);
        var save = Studio.Button(this, "Save widget", 658, 626, 122, () =>
        {
            if (string.IsNullOrWhiteSpace(Draft.Name)) { name.Focus(); return; }
            if (Draft.Kind != WidgetKind.Static)
            {
                try { Draft.File = WidgetData.FullPath(Draft.File); }
                catch (Exception ex) { status.Text = ex.Message; path.Focus(); return; }
            }
            Draft.Name = Draft.Name.Trim();
            DialogResult = DialogResult.OK;
        }, true);
        AcceptButton = save;
        debounce.Tick += (_, _) => RefreshText();
        Shown += (_, _) => RefreshText();
    }

    void Schedule()
    {
        revision++;
        debounce.Stop();
        debounce.Start();
    }

    async void RefreshText()
    {
        debounce.Stop();
        int request = ++revision;
        var copy = Draft with { };
        string? value = null, error = null;
        try { value = await Task.Run(() => WidgetData.Preview(copy)); }
        catch (Exception e) { error = e.Message; }
        if (IsDisposed || request != revision) return;
        if (error == null)
        {
            Draft.LastGood = value;
            Draft.Updated = DateTime.Now;
        }
        Draft.Error = error;
        status.ForeColor = error == null ? Studio.Accent : Color.Firebrick;
        status.Text = error ?? (Draft.Kind == WidgetKind.Static ? "Static text" : "File loaded • automatic updates on save");
        paint.Reset();
        preview.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { revision++; debounce.Dispose(); paint.Dispose(); }
        base.Dispose(disposing);
    }

    sealed class PreviewPanel : Panel { public PreviewPanel() => DoubleBuffered = true; }
}
