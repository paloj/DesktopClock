using System.Drawing.Drawing2D;

namespace DesktopClock;

sealed class TileStyleEditor : Form
{
    internal TileStyle Style { get; private set; }
    internal SummonMotion Motion { get; private set; }
    readonly List<Action> readers = [];
    readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    readonly Panel preview = new BufferedPreview();
    readonly Bitmap icon = SystemIcons.Application.ToBitmap();
    readonly TabControl tabs = new() { Bounds = new(18, 212, 626, 350) };
    bool syncing, over, down;
    long? started;

    internal TileStyleEditor(TileStyle style, SummonMotion motion, bool individual = false)
    {
        Style = style;
        Motion = motion;
        Studio.Dialog(this, individual ? "Shortcut appearance" : "Tile appearance and animations", 662, 634);
        Studio.Label(this, individual ? "Shortcut appearance" : "Dashboard tiles", 18, 14, 262, 32, true);
        Studio.Label(this, "Preset", 310, 21, 64);
        var preset = new ComboBox { Bounds = new(378, 17, 266, 28), DropDownStyle = ComboBoxStyle.DropDownList };
        preset.Items.AddRange(["Custom", "Default", .. TileStyle.Presets.Keys]);
        preset.SelectedIndex = 0;
        preset.SelectionChangeCommitted += (_, _) =>
        {
            if (preset.SelectedIndex == 0) return;
            var pick = preset.SelectedIndex == 1 ? new TileStyle() : TileStyle.Presets[(string)preset.SelectedItem!];
            Style = pick with { Width = Style.Width, Height = Style.Height, Gap = Style.Gap, Bottom = Style.Bottom };
            Sync();
        };
        preview.Bounds = new(18, 56, 626, 140);
        preview.Paint += PaintSample;
        preview.MouseEnter += (_, _) => { over = true; preview.Invalidate(); };
        preview.MouseLeave += (_, _) => { over = down = false; preview.Invalidate(); };
        preview.MouseDown += (_, _) => { down = true; preview.Invalidate(); };
        preview.MouseUp += (_, _) => { down = false; preview.Invalidate(); };
        timer.Tick += (_, _) => preview.Invalidate();
        Controls.AddRange([preset, preview, tabs]);
        TabPage Page(string name)
        {
            var page = new TabPage(name) { BackColor = Color.White, AutoScroll = true };
            tabs.TabPages.Add(page);
            return page;
        }
        void Changed()
        {
            preset.SelectedIndex = 0;
            preview.Invalidate();
        }
        void Slider(TabPage page, int row, string label, int min, int max, Func<int> read, Action<int> write)
        {
            int y = 16 + row * 42;
            Studio.Label(page, label, 14, y + 3, 184);
            var track = new TrackBar { AccessibleName = label, Bounds = new(196, y, 309, 28),
                Minimum = min, Maximum = max, TickStyle = TickStyle.None, AutoSize = false };
            var number = new NumericUpDown { AccessibleName = label, Bounds = new(516, y, 84, 26), Minimum = min, Maximum = max };
            track.ValueChanged += (_, _) => { if (!syncing) number.Value = track.Value; };
            number.ValueChanged += (_, _) =>
            {
                if (syncing) return;
                int value = (int)number.Value;
                write(value);
                track.Value = value;
                Changed();
            };
            readers.Add(() => number.Value = track.Value = read());
            page.Controls.AddRange([track, number]);
        }
        void ColorField(TabPage page, int row, string label, Func<string> read, Action<string> write)
        {
            int y = 12 + row * 42;
            Studio.Label(page, label, 14, y + 7, 180);
            var sample = new Panel { Bounds = new(200, y + 1, 295, 31), BorderStyle = BorderStyle.FixedSingle };
            page.Controls.Add(sample);
            var button = Studio.Button(page, "", 510, y, 90, () =>
            {
                using var picker = new ColorDialog { Color = sample.BackColor, FullOpen = true };
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                write($"#{picker.Color.ToArgb() & 0xFFFFFF:X6}");
                Sync();
                Changed();
            });
            sample.Cursor = Cursors.Hand;
            sample.Click += (_, _) => button.PerformClick();
            readers.Add(() => { button.Text = read(); sample.BackColor = ColorTranslator.FromHtml(read()); });
        }
        void Choice(TabPage page, int row, string label, string[] items, Func<string> read, Action<string> write)
        {
            int y = 16 + row * 42;
            Studio.Label(page, label, 14, y + 3, 180);
            var list = new ComboBox { Bounds = new(200, y, 400, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            list.Items.AddRange(items);
            list.SelectionChangeCommitted += (_, _) => { write((string)list.SelectedItem!); Changed(); };
            page.Controls.Add(list);
            readers.Add(() => list.SelectedItem = read());
        }

        var face = Page("Surface");
        ColorField(face, 0, "Background", () => Style.Fill, v => Style = Style with { Fill = v });
        Slider(face, 1, "Opacity (%)", 0, 100, () => Style.Opacity, v => Style = Style with { Opacity = v });
        Slider(face, 2, "Corner radius (%)", 0, 50, () => Style.Radius, v => Style = Style with { Radius = v });
        ColorField(face, 3, "Border", () => Style.Border, v => Style = Style with { Border = v });
        Slider(face, 4, "Border width", 0, 20, () => Style.BorderWidth, v => Style = Style with { BorderWidth = v });
        Slider(face, 5, "Border opacity (%)", 0, 100, () => Style.BorderOpacity, v => Style = Style with { BorderOpacity = v });
        Slider(face, 6, "Shadow (%)", 0, 100, () => Style.Shadow, v => Style = Style with { Shadow = v });

        var text = Page("Icon and label");
        Slider(text, 0, "Icon size (%)", 1, 100, () => Style.IconSize, v => Style = Style with { IconSize = v });
        Slider(text, 1, "Icon opacity (%)", 0, 100, () => Style.IconOpacity, v => Style = Style with { IconOpacity = v });
        Choice(text, 2, "Label position", TileStyle.Positions, () => Style.LabelPosition, v => Style = Style with { LabelPosition = v });
        var fonts = FontFamily.Families;
        Choice(text, 3, "Font", fonts.Select(f => f.Name).ToArray(), () => Style.LabelFont, v => Style = Style with { LabelFont = v });
        foreach (var font in fonts) font.Dispose();
        Slider(text, 4, "Label size", 6, 96, () => Style.LabelSize, v => Style = Style with { LabelSize = v });
        ColorField(text, 5, "Label color", () => Style.LabelColor, v => Style = Style with { LabelColor = v });

        var fx = Page("Glow and hover");
        ColorField(fx, 0, "Glow", () => Style.GlowColor, v => Style = Style with { GlowColor = v });
        Slider(fx, 1, "Glow strength (%)", 0, 100, () => Style.Glow, v => Style = Style with { Glow = v });
        Slider(fx, 2, "Extra hover glow (%)", 0, 100, () => Style.HoverGlow, v => Style = Style with { HoverGlow = v });
        Slider(fx, 3, "Hover brightness (%)", 0, 100, () => Style.HoverLight, v => Style = Style with { HoverLight = v });
        Slider(fx, 4, "Hover zoom (%)", 0, 50, () => Style.HoverZoom, v => Style = Style with { HoverZoom = v });
        Slider(fx, 5, "Press depth (%)", 0, 50, () => Style.PressDepth, v => Style = Style with { PressDepth = v });
        Slider(fx, 6, "Hover duration (ms)", 0, 1000, () => Style.HoverMs, v => Style = Style with { HoverMs = v });

        if (!individual)
        {
            var row = Page("Automatic row");
            Slider(row, 0, "Tile width", 16, 1024, () => Style.Width, v => Style = Style with { Width = v });
            Slider(row, 1, "Tile height", 16, 1024, () => Style.Height, v => Style = Style with { Height = v });
            Slider(row, 2, "Horizontal gap", 0, 256, () => Style.Gap, v => Style = Style with { Gap = v });
            Slider(row, 3, "Bottom margin", 0, 512, () => Style.Bottom, v => Style = Style with { Bottom = v });
            Studio.Label(row, "Sizes use pixels at 100% Windows scaling. The row shrinks to fit small screens. Use Layout editor to position and resize individual tiles.", 14, 200, 565, 80);
            var animation = Page("Summon");
            var enable = new CheckBox { Text = "Animate summon and dismissal", Checked = Motion.Enabled, AutoSize = true, Location = new(15, 16) };
            enable.CheckedChanged += (_, _) => Motion = Motion with { Enabled = enable.Checked };
            animation.Controls.Add(enable);
            Slider(animation, 1, "Fade in (ms)", 0, 2000, () => Motion.FadeIn, v => Motion = Motion with { FadeIn = v });
            Slider(animation, 2, "Fade out (ms)", 0, 2000, () => Motion.FadeOut, v => Motion = Motion with { FadeOut = v });
            Slider(animation, 3, "Background fade (ms)", 0, 2000, () => Motion.BackgroundFade, v => Motion = Motion with { BackgroundFade = v });
            Slider(animation, 4, "Tile zoom (%)", 0, 50, () => Motion.Zoom, v => Motion = Motion with { Zoom = v });
            Slider(animation, 5, "Delay per tile (ms)", 0, 500, () => Motion.Stagger, v => Motion = Motion with { Stagger = v });
            Choice(animation, 6, "Easing", SummonMotion.Curves, () => Motion.Easing, v => Motion = Motion with { Easing = v });
        }
        ClockHelp.Attach(this, "Tile appearance and motion", 18, 580);
        if (!individual) Studio.Button(this, "Replay animation", 114, 580, 164, () =>
        {
            started = Environment.TickCount64;
            timer.Start();
        });
        CancelButton = Studio.Button(this, "Cancel", 410, 580, 104, Close);
        AcceptButton = Studio.Button(this, "OK", 524, 580, 120, () => DialogResult = DialogResult.OK, true);
        Sync();
    }

    void Sync()
    {
        syncing = true;
        foreach (var read in readers) read();
        syncing = false;
        preview.Invalidate();
    }

    void PaintSample(object? sender, PaintEventArgs e)
    {
        TileFrame frame = default;
        if (started is long start)
        {
            long elapsed = Environment.TickCount64 - start;
            int leave = Math.Max(Motion.BackgroundFade, Motion.FadeIn + 2 * Motion.Stagger) + 600;
            if (!Motion.Enabled || elapsed >= leave + Motion.FadeOut)
            {
                timer.Stop();
                started = null;
            }
            else frame = elapsed < leave ? new(Motion, elapsed) : new(Motion, elapsed - leave, true);
        }
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var bg = new LinearGradientBrush(preview.ClientRectangle, Studio.Accent, Studio.Ink, 25f);
        g.FillRectangle(bg, preview.ClientRectangle);
        using var tint = new SolidBrush(Color.FromArgb((int)(135 * frame.Background), Color.Black));
        g.FillRectangle(tint, preview.ClientRectangle);
        float k = Math.Min(preview.Height * .7f / Style.Height, preview.Width * .9f / (3 * Style.Width + 2 * Style.Gap));
        for (int i = 0; i < 3; i++)
        {
            float p = frame.Tile(i);
            float hover = over && i == 1 ? 1 : 0;
            float zoom = 1 + (hover * (Style.HoverZoom - (down ? Style.PressDepth : 0)) - (1 - p) * Motion.Zoom) / 100;
            float w = Style.Width * k * zoom, h = Style.Height * k * zoom;
            float center = preview.Width / 2f + (i - 1) * (Style.Width + Style.Gap) * k;
            TilePainter.Draw(g, new(center - w / 2, (preview.Height - h) / 2, w, h), Style,
                i == 2 ? TileStrip.Add : i, new[] { "Browser", "Studio", "Add" }[i], i == 2 ? null : icon, hover, p);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); icon.Dispose(); }
        base.Dispose(disposing);
    }
    sealed class BufferedPreview : Panel { public BufferedPreview() => DoubleBuffered = true; }
}
