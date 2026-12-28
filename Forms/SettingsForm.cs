namespace DesktopClock;

sealed partial class ClockApplicationContext
{
    Form? dialog;
    Action? sync;
    void UpdateSettings() => sync?.Invoke();

    void OpenSettings()
    {
        var previous = GetForegroundWindow();
        var input = LastInputTime();
        var form = dialog is { IsDisposed: false } ? dialog : CreateSettings();
        if (!form.Visible) form.Show();
        if (form.WindowState == FormWindowState.Minimized)
            form.WindowState = FormWindowState.Normal;
        // A hidden startup flag can suppress the first native ShowWindow even
        // though WinForms already considers the form visible.
        if (!IsWindowVisible(form.Handle))
            ShowWindow(form.Handle, 1); // SW_SHOWNORMAL
        form.BringToFront();
        form.Activate();
        // Show and menu teardown both post messages. Check once after those messages
        // run, without taking focus back from a new click, app or modal dialog.
        form.BeginInvoke(() =>
        {
            if (dialog != form || form.IsDisposed || !form.Visible || !form.Enabled ||
                form.WindowState == FormWindowState.Minimized || TrayMenu.Visible || DashboardMenu.Visible)
                return;
            var foreground = GetForegroundWindow();
            if (foreground == form.Handle || input == null || LastInputTime() != input) return;
            if (foreground == 0 || foreground == previous || foreground == clock.Handle)
                SetForegroundWindow(form.Handle);
        });
    }

    internal Form CreateSettings()
    {
        var form = new Form
        {
            Text = "Desktop Clock settings", Icon = tray.Icon,
            StartPosition = FormStartPosition.CenterScreen,
            AutoScaleMode = AutoScaleMode.Dpi, AutoScaleDimensions = new SizeF(96,96),
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
            ClientSize = new Size(460, 720), AutoScroll = true
        };
        bool updating = false;
        var preview = new Preview { Bounds = new(16, 16, 428, 144) };
        form.Controls.Add(preview);
        var timer = new System.Windows.Forms.Timer();
        timer.Tick += (_, _) =>
        {
            preview.Invalidate();
            timer.Interval = ClockMotion.At(DateTime.Now, settings).NextDelay;
        };
        var readers = new List<Action>();
        void Label(string text, int y) => form.Controls.Add(new Label
            { Text = text, AutoSize = true, Location = new(16, y + 4) });
        ComboBox Choice(string title, int y, Action<int> change)
        {
            Label(title, y);
            var box = new ComboBox { Bounds = new(128, y, 316, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            box.SelectedIndexChanged += (_, _) =>
            {
                if (!updating && box.SelectedIndex >= 0) change(box.SelectedIndex);
            };
            form.Controls.Add(box);
            return box;
        }
        var display = Choice("Display", 174, i => SelectDisplay(screens[i]));
        var style = Choice("Clock style", 207, i => Change(s => s.Style = (ClockStyle)i));
        style.Items.AddRange(Styles);
        DisplayInfo[]? last = null;
        readers.Add(() =>
        {
            if (last != screens)
            {
                last = screens;
                display.Items.Clear();
                display.Items.AddRange(screens);
            }
            display.SelectedIndex = Array.FindIndex(screens, d => d.Id == settings.Display);
            style.SelectedIndex = (int)settings.Style;
            form.TopMost = settings.TopMost && !settings.Dashboard;
        });

        Button ButtonAt(string title, int x, int y, Action click, int width = 206)
        {
            var button = new Button { Text = title, Bounds = new(x, y, width, 32) };
            button.Click += (_, _) => click();
            form.Controls.Add(button);
            return button;
        }
        ButtonAt("Clock color…", 16, 242, () => PickColor(true), 116);
        ButtonAt("Background color…", 138, 242, () => PickColor(false), 142);
        string? CustomColor() => settings.Style == ClockStyle.SevenSegment ? settings.SegmentColor : settings.FlipCardColor;
        void SetCustomColor(string? color) => Change(s =>
        {
            if (s.Style == ClockStyle.SevenSegment) s.SegmentColor = color;
            else if (s.Style == ClockStyle.RetroFlip) s.FlipCardColor = color;
        });
        var colorButton = ButtonAt("", 286, 242, () =>
            PickColor(CustomColor() ?? settings.Foreground, SetCustomColor), 158);
        var follow = new LinkLabel { Location = new(238, 594), AutoSize = true };
        follow.LinkClicked += (_, _) => SetCustomColor(null);
        form.Controls.Add(follow);
        readers.Add(() =>
        {
            bool led = settings.Style == ClockStyle.SevenSegment;
            colorButton.Visible = HasBackground();
            colorButton.Text = led ? "Dim segment color…" : "Flip card color…";
            follow.Visible = HasBackground() && CustomColor() != null;
            follow.Text = led ? "Match dim segments to clock" : "Match cards to clock";
        });
        void Slider(string title, int y, int min, Func<int> read, Action<int> write,
            int left = 120, Func<bool>? visible = null)
        {
            var caption = new Label { Text = title, Location = new(16, y + 4), AutoSize = true };
            var track = new TrackBar { AccessibleName = title, Minimum = min, Maximum = 100, TickStyle = TickStyle.None,
                Bounds = new(left, y, 380 - left, 30), AutoSize = false };
            var value = new Label { Location = new(390, y + 4), AutoSize = true };
            track.ValueChanged += (_, _) => { if (!updating) write(track.Value); };
            readers.Add(() =>
            {
                caption.Visible = track.Visible = value.Visible = visible?.Invoke() ?? true;
                track.Value = read();
                value.Text = $"{track.Value}%";
            });
            form.Controls.AddRange([caption, track, value]);
        }
        Slider("Background opacity", 279, 0, () => settings.BackgroundOpacity, v => Change(s => s.BackgroundOpacity = v), 160);
        Slider("Clock size", 310, 10, () => settings.Size, v => Change(s => s.Size = v));
        Slider("Brightness", 341, 1, () => settings.Brightness, v => Change(s => s.Brightness = v));
        Slider("Digit glow", 372, 0, () => settings.Glow, v => Change(s => s.Glow = v));
        bool HasBackground() => settings.Style is ClockStyle.SevenSegment or ClockStyle.RetroFlip;
        Slider("Number background transparency", 403, 0,
            () => settings.Style == ClockStyle.SevenSegment ? settings.SegmentTransparency : settings.FlipTransparency,
            v => Change(s =>
            {
                if (s.Style == ClockStyle.SevenSegment) s.SegmentTransparency = v;
                else if (s.Style == ClockStyle.RetroFlip) s.FlipTransparency = v;
            }), 238, HasBackground);
        Slider("Number background glow", 434, 0,
            () => settings.Style == ClockStyle.SevenSegment ? settings.SegmentBackgroundGlow : settings.FlipBackgroundGlow,
            v => Change(s =>
            {
                if (s.Style == ClockStyle.SevenSegment) s.SegmentBackgroundGlow = v;
                else if (s.Style == ClockStyle.RetroFlip) s.FlipBackgroundGlow = v;
            }), 238, HasBackground);
        int index = 0;
        void Check(string title, Func<bool> read, Action<bool> write, bool clockOnly = false)
        {
            var check = new CheckBox { Text = title, AutoSize = true,
                Location = new(16 + 222 * (index % 2), 470 + 31 * (index / 2)) };
            index++;
            check.CheckedChanged += (_, _) => { if (!updating) write(check.Checked); };
            readers.Add(() =>
            {
                check.Enabled = !clockOnly || !settings.Dashboard;
                check.Checked = check.Enabled && read();
            });
            form.Controls.Add(check);
        }
        Check("Show clock", () => settings.Enabled, v => Change(s => s.Enabled = v));
        Check("24-hour format", () => settings.Use24Hour, v => Change(s => s.Use24Hour = v));
        Check("Show seconds", () => settings.Seconds, v => Change(s => s.Seconds = v));
        Check("Always on top", () => settings.TopMost, v => Change(s => s.TopMost = v), true);
        Check("Show date", () => settings.Date, v => Change(s => s.Date = v));
        Check("Show weekday", () => settings.Weekday, v => Change(s => s.Weekday = v));
        Check("Burn-in protection", () => settings.Shift, v => Change(s => s.Shift = v));
        Check("Start with Windows", () => settings.Startup, SetStartup);
        Check("Visibility hotkey", () => settings.Hotkey, SetHotkey, true);
        var hotkeyLink = new LinkLabel { Text = "Change…", AutoSize = true, Location = new(160, 594) };
        hotkeyLink.LinkClicked += (_, _) => ChooseVisibilityKey();
        form.Controls.Add(hotkeyLink);
        readers.Add(() => hotkeyLink.Enabled = !settings.Dashboard);
        ButtonAt("Reset to defaults", 16, 635, () =>
        {
            if (settings.Startup) SetStartup(false);
            clock.SetHotkey(false);
            settings = new() { Display = settings.Display, Startup = settings.Startup, TaskPanels = settings.TaskPanels, Widgets = settings.Widgets, Shortcuts = settings.Shortcuts,
                Placements = settings.Placements.Where(p => p.Key.StartsWith("widget:") || p.Key.StartsWith("tile:") || p.Key.StartsWith("tasks:")).ToDictionary() };
            Apply();
            ScheduleSave();
        }, 124);
        ButtonAt("Dashboard…", 146, 635, OpenDashboard, 118);
        ClockHelp.Attach(form, "Clock settings", 270, 635);
        ButtonAt("Tasks…", 354, 635, () => OpenTasks(form), 90);
        ButtonAt("Done", 16, 674, form.Close, 428);
        var effects = new GroupBox { Bounds = new(460, 16, 252, 350) };
        form.Controls.Add(effects);
        ClockHelp.Section(effects, () => settings.Style == ClockStyle.SevenSegment ? "Seven Segment LED" : "Retro Flip Clock");
        bool IsLed() => settings.Style == ClockStyle.SevenSegment;
        void Effect(string title, int row, Func<int> read, Action<int> write, bool duration = false, bool flip = false,
            bool zeroIsOff = true)
        {
            int y = 26 + row * 50;
            var caption = new Label { Text = title, Location = new(12, y), AutoSize = true };
            var value = new Label { Bounds = new(155, y, 82, 20), TextAlign = ContentAlignment.TopRight };
            var track = new TrackBar
            {
                AccessibleName = title, Maximum = duration ? 800 : 100, SmallChange = duration ? 10 : 1,
                LargeChange = duration ? 50 : 10, TickStyle = TickStyle.None,
                AutoSize = false, Bounds = new(8, y + 22, 234, 30)
            };
            track.ValueChanged += (_, _) => { if (!updating) write(track.Value); };
            readers.Add(() =>
            {
                caption.Visible = value.Visible = track.Visible = flip ? settings.Style == ClockStyle.RetroFlip : IsLed();
                track.Value = read();
                value.Text = track.Value == 0 && zeroIsOff ? "Off" : duration ? $"{track.Value} ms" : $"{track.Value}%";
            });
            effects.Controls.AddRange([caption, value, track]);
        }
        Effect("Fade in", 0, () => settings.FadeInMs, v => Change(s => s.FadeInMs = v), duration: true);
        Effect("Fade out", 1, () => settings.FadeOutMs, v => Change(s => s.FadeOutMs = v), duration: true);
        Effect("Random flicker", 2, () => settings.Flicker, v => Change(s => s.Flicker = v));
        Effect("Outside aging", 3, () => settings.Wear, v => Change(s => s.Wear = v));
        Effect("Inside aging", 4, () => settings.InsideWear, v => Change(s => s.InsideWear = v));
        Effect("Corner sharpness", 5, () => settings.SegmentCornerSharpness,
            v => Change(s => s.SegmentCornerSharpness = v), zeroIsOff: false);
        Effect("Flip speed", 0, () => settings.FlipSpeed, v => Change(s => s.FlipSpeed = v), flip: true);
        var hint = new Label { AutoSize = true, Location = new(12, 104), Text = "Move right for faster flips." };
        effects.Controls.Add(hint);
        var dateOptions = new GroupBox { Text = "Date and weekday", Bounds = new(460, 420, 252, 116) };
        var fonts = new ComboBox
        {
            AccessibleName = "Date and weekday font", DropDownStyle = ComboBoxStyle.DropDownList,
            Bounds = new(12, 28, 228, 26), DropDownWidth = 310
        };
        fonts.Items.Add("Clock style default");
        foreach (var family in FontFamily.Families)
        {
            using (family)
                if (!family.Name.StartsWith('@'))
                    fonts.Items.Add(family.Name);
        }
        fonts.SelectedIndexChanged += (_, _) =>
        {
            if (!updating) Change(s => s.DateFont = fonts.SelectedIndex > 0 ? (string?)fonts.SelectedItem : null);
        };
        var ageDate = new CheckBox { Text = "Apply aging to date and weekday", Location = new(12, 228), AutoSize = true };
        ageDate.CheckedChanged += (_, _) => { if (!updating) Change(s => s.AgeDate = ageDate.Checked); };
        dateOptions.Controls.AddRange([fonts, ageDate]);
        form.Controls.Add(dateOptions);
        ClockHelp.Section(dateOptions, () => "Date and weekday");
        var dateColor = new Button { Text = "Text color…", Bounds = new(12, 60, 110, 30) };
        var matchColor = new Button { Text = "Match clock", Bounds = new(128, 60, 112, 30) };
        dateColor.Click += (_, _) => PickColor(settings.DateColor ?? settings.Foreground,
            color => Change(s => s.DateColor = color));
        matchColor.Click += (_, _) => Change(s => s.DateColor = null);
        dateOptions.Controls.AddRange([dateColor, matchColor]);
        void DateSlider(string label, int y, int min, int max, Func<int> get, Action<int> set)
        {
            var title = new Label { Text = label, Location = new(12, y + 4), AutoSize = true };
            var slider = new TrackBar { AccessibleName = "Date " + label, Minimum = min, Maximum = max,
                TickStyle = TickStyle.None, AutoSize = false, Bounds = new(62, y, 128, 30) };
            var value = new Label { Location = new(192, y + 4), AutoSize = true };
            slider.ValueChanged += (_, _) => { if (!updating) set(slider.Value); };
            dateOptions.Controls.AddRange([title, slider, value]);
            readers.Add(() =>
            {
                slider.Value = get();
                value.Text = slider.Value + (label == "Gap" ? "" : "%");
            });
        }
        DateSlider("Size", 100, 1, 400, () => settings.DateSize, v => Change(s => s.DateSize = v));
        DateSlider("Glow", 140, 0, 100, () => settings.DateGlow, v => Change(s => s.DateGlow = v));
        DateSlider("Gap", 180, 0, 200, () => settings.DateGap, v => Change(s => s.DateGap = v));
        ButtonAt("Mods…", 460, 635, () => OpenMods(form), 92);
        ButtonAt("Layout editor…", 560, 635, () => OpenPlacement(form), 152);
        readers.Add(() =>
        {
            effects.Text = IsLed() ? "LED effects" : "Flip animation";
            hint.Visible = !IsLed();
            effects.Height = form.LogicalToDeviceUnits(IsLed() ? 330 : 142);
            effects.Visible = HasBackground();
            dateOptions.Top = HasBackground() ? effects.Bottom + preview.Top : preview.Top;
            matchColor.Enabled = settings.DateColor != null;
            dateOptions.Height = form.LogicalToDeviceUnits(IsLed() ? 260 : 222);
            ageDate.Visible = IsLed();
            ageDate.Checked = settings.AgeDate;
            fonts.SelectedIndex = settings.DateFont == null ? 0 : Math.Max(0, fonts.Items.IndexOf(settings.DateFont));
            int width = effects.Right + preview.Left;
            if (form.ClientSize.Width != width)
                form.ClientSize = new Size(width, form.ClientSize.Height);
        });
        sync = () =>
        {
            updating = true;
            foreach (var read in readers) read();
            preview.Options = settings;
            preview.Invalidate();
            timer.Interval = ClockMotion.At(DateTime.Now, settings).NextDelay;
            timer.Start();
            updating = false;
        };
        void RefreshWidgets() => preview.Invalidate();
        DataChanged += RefreshWidgets;
        sources.Configure(settings.Widgets);
        form.FormClosed += (_, _) =>
        {
            DataChanged -= RefreshWidgets;
            timer.Dispose(); dialog = null; sync = null;
            if (!clock.Visible && !managing) sources.Configure(null);
        };
        sync();
        return dialog = form;
    }

    sealed class Preview : Control
    {
        readonly ClockRenderer renderer = new();
        internal ClockSettings Options = new();
        public Preview() => DoubleBuffered = true;
        protected override void OnPaint(PaintEventArgs e) => renderer.Draw(e.Graphics, ClientSize, Options, DateTime.Now, preview: true);
        protected override void Dispose(bool disposing)
        {
            if (disposing) renderer.Dispose();
            base.Dispose(disposing);
        }
    }
}
