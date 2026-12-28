using DesktopClock;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

static partial class Tests
{
    [DllImport("user32.dll")]
    static extern int GetGuiResources(IntPtr process, int flags);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);

    static void Check(bool valid, string message)
    {
        if (!valid) throw new Exception(message);
    }

    static void TestLedFade()
    {
        var s = new ClockSettings { Style = ClockStyle.SevenSegment, Size = 100,
            Foreground = "#FFFFFF", Brightness = 100, Glow = 0, FadeInMs = 400, FadeOutMs = 200,
            Wear = 0, InsideWear = 0, SegmentCornerSharpness = 100, SegmentTransparency = 100 };
        var boundary = new DateTime(2026, 12, 31, 0, 0, 2);
        var start = ClockMotion.At(boundary, s);
        var middle = ClockMotion.At(boundary.AddMilliseconds(100), s);
        var tail = ClockMotion.At(boundary.AddMilliseconds(150), s);
        var end = ClockMotion.At(boundary.AddMilliseconds(200), s);
        Check(start.Fall == 0 && middle.Fall == .75f && tail.Fall == .9375f && end.Fall == 1,
            "LED fade has a quick drop and a lingering tail within its configured duration");
        Check(middle.Rise == .25f && end.Rise == .5f && end.NextDelay == 30,
            "LED fade-in and frame scheduling remain independent");

        using var bitmap = new Bitmap(476, 100);
        using var canvas = Graphics.FromImage(bitmap);
        using var renderer = new ClockRenderer();
        renderer.Draw(canvas, bitmap.Size, s, boundary.AddMilliseconds(100));
        Check(bitmap.GetPixel(464, 72).R is >= 62 and <= 65, "Fading bar at quarter power");
        renderer.Draw(canvas, bitmap.Size, s, boundary.AddMilliseconds(150));
        Check(bitmap.GetPixel(464, 72).R is >= 14 and <= 17, "Fading bar retains a subtle afterglow");
        renderer.Draw(canvas, bitmap.Size, s, boundary.AddMilliseconds(200));
        Check(bitmap.GetPixel(464, 72).R == 0, "Fading bar is off at the configured duration");

        s.FadeOutMs = 0;
        Check(ClockMotion.At(boundary, s).Fall == 1, "Zero fade-out remains immediate");
    }

    static void TestLedCorners()
    {
        var defaults = SettingsService.Parse("{}");
        Check(defaults.SegmentCornerSharpness == 19, "Current corner sharpness is the default");
        Check(SettingsService.Parse("""{"SegmentCornerSharpness":-1}""").SegmentCornerSharpness == 0 &&
            SettingsService.Parse("""{"SegmentCornerSharpness":101}""").SegmentCornerSharpness == 100,
            "Corner sharpness is clamped");
        var roundSettings = new ClockSettings { SegmentCornerSharpness = 0 };
        Check(SettingsService.Parse(System.Text.Json.JsonSerializer.Serialize(roundSettings)).SegmentCornerSharpness == 0,
            "Corner sharpness persists");

        using var sharp = new GraphicsPath();
        using var round = new GraphicsPath();
        using var intermediate = new GraphicsPath();
        SevenSegmentRenderer.AddBar(sharp, 100);
        SevenSegmentRenderer.AddBar(round, 0);
        SevenSegmentRenderer.AddBar(intermediate, 50);
        Check(sharp.IsVisible(5, .1f) && !round.IsVisible(5, .1f) && !intermediate.IsVisible(5, .1f),
            "Corner sharpness rounds the vertices");
        foreach (var path in new[] { sharp, intermediate, round })
            Check(path.IsVisible(20, 1) && !path.IsVisible(20, -1) &&
                path.IsVisible(20, 9) && !path.IsVisible(20, 11),
                "Corner sharpness preserves straight edges");
        using var mask = SevenSegmentRenderer.WearMask("0", 0);
        Check(!mask.IsVisible(18, 1.1f) && mask.IsVisible(33, 1.1f),
            "Aging mask follows rounded corners and straight edges");

        var settings = new ClockSettings { Style = ClockStyle.SevenSegment, Size = 100,
            Foreground = "#FFFFFF", SegmentTransparency = 100, SegmentCornerSharpness = 100,
            Brightness = 100, Glow = 0, SegmentBackgroundGlow = 0, FadeInMs = 0, FadeOutMs = 0,
            Wear = 0, InsideWear = 0 };
        using var bitmap = new Bitmap(1904, 400);
        using var canvas = Graphics.FromImage(bitmap);
        using var renderer = new ClockRenderer();
        var time = new DateTime(2026, 1, 1);
        renderer.Draw(canvas, bitmap.Size, settings, time);
        var sharpCorner = bitmap.GetPixel(72, 4);
        var straightEdge = bitmap.GetPixel(100, 5);
        settings.SegmentCornerSharpness = 0;
        renderer.Draw(canvas, bitmap.Size, settings, time);
        Check(sharpCorner.R > bitmap.GetPixel(72, 4).R && straightEdge == bitmap.GetPixel(100, 5),
            "Live rendering updates corners without moving straight edges");

        using var context = new ClockApplicationContext(new() { Enabled = false }, _ => { });
        using var form = context.CreateSettings();
        form.Show();
        var style = form.Controls.OfType<ComboBox>().Single(c => c.Items.Contains("Seven Segment LED"));
        var effects = form.Controls.OfType<GroupBox>().Single(b => b.Text == "LED effects");
        var slider = effects.Controls.OfType<TrackBar>().Single(t => t.AccessibleName == "Corner sharpness");
        Check(slider.Visible && slider.Value == 19, "Corner sharpness control is visible for LED");
        slider.Value = 25;
        style.SelectedItem = "Retro Flip Clock";
        Check(!slider.Visible, "Corner sharpness control is hidden for other styles");
        style.SelectedItem = "Seven Segment LED";
        Check(slider.Visible && slider.Value == 25, "Corner sharpness survives style changes");
        form.Close();
    }

    static void TestSettingsDefaults()
    {
        var defaults = SettingsService.Parse("{}");
        Check(defaults.Display == null, "Monitor selection is not part of the defaults");
        Check(defaults.Style == ClockStyle.SevenSegment && defaults.Foreground == "#D90005" &&
            defaults.Size == 64 && defaults.Brightness == 88, "Clock appearance defaults match user settings");
        Check(defaults.Glow == 27 && defaults.FadeInMs == 39 && defaults.FadeOutMs == 255 &&
            defaults.Wear == 34 && defaults.InsideWear == 30, "Clock effect defaults match user settings");
        Check(defaults.SegmentBackgroundGlow == 9 && defaults.SegmentCornerSharpness == 19 &&
            defaults.SegmentTransparency == 91, "Segment defaults match user settings");
    }

    [STAThread]
    static void Main(string[] args)
    {
        static void Capture(Form window, string name)
        {
            using var image = new Bitmap(window.Width, window.Height);
            window.DrawToBitmap(image, new Rectangle(Point.Empty, window.Size));
            image.Save(Path.Combine(AppContext.BaseDirectory, name + ".png"), ImageFormat.Png);
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        if (args.Length == 2 && args[0] == "--hold-display")
        {
            var lease = ClockInstances.ClaimDisplay(args[1]);
            if (lease == null) throw new Exception("Test display is already claimed");
            Console.WriteLine("CLAIMED");
            Console.Out.Flush();
            Console.In.ReadLineAsync().Wait(TimeSpan.FromSeconds(10));
            ClockInstances.ReleaseDisplay(lease);
            return;
        }
        if (args.FirstOrDefault() == "--perf") { Performance.Run(args); return; }
        if (args.Contains("--interactive"))
        {
            if (MessageBox.Show("Start the Settings focus checks and the full Windows test suite?",
                "Desktop Clock focus tests", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            TestFocus();
        }
        if (args.Contains("--task-fixture")) { TaskFixture(); return; }
        if (args.Contains("--tasks")) { TestTasks(); return; }
        if (args.Contains("--focus")) { TestFocus(); return; }
        if (args.Contains("--reset-test")) { TestReset(); return; }
        if (args.Contains("--multi-display")) { TestMultiDisplay(); return; }
        if (args.Contains("--led-fade")) { TestLedFade(); return; }
        if (args.Contains("--led-corners")) { TestLedCorners(); return; }
        if (args.Contains("--settings-defaults")) { TestSettingsDefaults(); return; }
        if (args.Contains("--dashboard"))
        {
            TestDashboard(Capture);
            return;
        }
        if (args.Contains("--addon-stress"))
        {
            TestAddonZoo();
            return;
        }
        TestLedFade();
        TestSettingsDefaults();
        TestLedCorners();
        TestMultiDisplay();
        TestReset();
        TestHelp(Capture);
        TestWidgets(Capture);
        TestAddonZoo();
        var now = new DateTime(2026, 12, 31, 23, 59, 58, 950);
        Check(ClockForm.Delay(now, true) == 50 && ClockForm.Delay(now, false) == 1050, "Rollover");
        var options = SettingsService.Parse("""{"Size":500,"Brightness":0,"Foreground":"invalid"}""");
        Check(options.Size == 100 && options.Brightness == 1 && options.Foreground == "#FFFFFF", "Validation");
        var primary = new DisplayInfo("A", "A", new(0,0,1920,1080), true);
        var secondary = new DisplayInfo("B", "B", new(-1080,0,1080,1920), false);
        Check(DisplayService.Resolve([primary,secondary], options) == secondary, "Default");
        Check(DisplayService.Resolve([primary], options) == null && options.Enabled, "Missing");
        Check(DisplayService.Resolve([secondary,secondary], options) == null, "Duplicate");
        Check(DisplayService.Resolve([secondary,primary], options) == secondary, "Reconnected");
        Console.WriteLine($"Detected {DisplayService.Read().Length} monitor(s) for {Screen.AllScreens.Length} screen(s)");
        using (var context = new ClockApplicationContext(new() { Enabled = false }, _ => {}))
        {
            var menu = context.TrayMenu;
            menu.Show(Cursor.Position);
            Application.DoEvents();
            Check(menu.Visible, "First tray menu opens");
            menu.Items.Cast<ToolStripItem>().Single(i => i.Text == "Settings…").PerformClick();
            Application.DoEvents();
            var settings = Application.OpenForms.Cast<Form>().Single(f => f.Text == "Desktop Clock settings");
            for (int attempt = 0; attempt < 20 && Form.ActiveForm != settings; attempt++)
            {
                Thread.Sleep(20);
                Application.DoEvents();
            }
            Check(!menu.Visible && IsWindowVisible(settings.Handle) && Form.ActiveForm == settings,
                $"First tray request: menu={menu.Visible}, visible={IsWindowVisible(settings.Handle)}, active={Form.ActiveForm == settings}, {FocusState()}");
            settings.WindowState = FormWindowState.Minimized;
            context.RequestSettings();
            Application.DoEvents();
            Check(settings.Visible && settings.WindowState == FormWindowState.Normal, "Restore via second launch");
            var seconds = settings.Controls.OfType<CheckBox>().Single(c => c.Text == "Show seconds");
            seconds.Checked = false;
            Check(!seconds.Checked, "Live settings");
            var style = settings.Controls.OfType<ComboBox>().Single(c => c.Items.Contains("Seven Segment LED"));
            TrackBar Slider(string name) => settings.Controls.OfType<TrackBar>().Single(t => t.AccessibleName == name);
            Check(Slider("Background opacity").Value == 100, "Solid background by default");
            Slider("Background opacity").Value = 35;
            var transparency = Slider("Number background transparency");
            var glow = Slider("Number background glow");
            style.SelectedItem = "Modern Minimal";
            Check(!glow.Visible && Slider("Digit glow").Value == 27, "Default glow");
            Slider("Digit glow").Value = 50;
            Check(!transparency.Visible, "Hidden for Modern Minimal");
            style.SelectedItem = "Seven Segment LED";
            TrackBar Effect(string name) => settings.Controls.OfType<GroupBox>().Single(b => b.Text != "Date and weekday").Controls
                .OfType<TrackBar>().Single(t => t.AccessibleName == name);
            Check(Effect("Fade in").Visible && !Effect("Flip speed").Visible, "LED effects panel");
            Effect("Fade in").Value = 250;
            Effect("Random flicker").Value = 40;
            Effect("Outside aging").Value = 50;
            Effect("Inside aging").Value = 80;
            var dateOptions = settings.Controls.OfType<GroupBox>().Single(b => b.Text == "Date and weekday");
            dateOptions.Controls.OfType<ComboBox>().Single().SelectedItem = "Arial";
            dateOptions.Controls.OfType<CheckBox>().Single().Checked = true;
            Check(transparency.Visible && transparency.Value == 91, "LED default");
            transparency.Value = 99;
            glow.Value = 25;
            style.SelectedItem = "Retro Flip Clock";
            Check(Effect("Flip speed").Visible && !Effect("Fade in").Visible, "Flip panel");
            Effect("Flip speed").Value = 60;
            Check(glow.Visible && glow.Value == 0, "Flip glow default");
            glow.Value = 45;
            Check(transparency.Visible && transparency.Value == 86, "Flip default");
            transparency.Value = 70;
            style.SelectedItem = "Seven Segment LED";
            Check(transparency.Value == 99, "Independent transparency");
            Check(Effect("Fade in").Value == 250, "LED effects retained");
            Check(Effect("Outside aging").Value == 50 && Effect("Inside aging").Value == 80 &&
                dateOptions.Controls.OfType<CheckBox>().Single().Checked, "Independent wear retained");
            Check(glow.Value == 25 && Slider("Digit glow").Value == 50, "Independent glow");
            Capture(settings, "settings-ui");
            CheckHelp(settings, "Clock settings");
            TestManager(settings, Capture);
            settings.Close();
            context.RequestSettings();
            Application.DoEvents();
            var reopened = Application.OpenForms.Cast<Form>().Single(f => f.Text == "Desktop Clock settings");
            Check(IsWindowVisible(reopened.Handle) && Form.ActiveForm == reopened, "Reopen after closing");
            reopened.Close();
        }
        TestDashboard(Capture);
        using var form = new ClockForm(() => {});
        var customized = new ClockSettings { Date = true, Weekday = true, Use24Hour = false, DateGlow = 50,
            DateColor = "#33FF11", Style = ClockStyle.SevenSegment, Wear = 30, AgeDate = true,
            Size = 85, Glow = 0, SegmentBackgroundGlow = 0 };
        using (var editor = new PlacementForm(customized, new Size(1920,1080), _ => {}))
        {
            editor.Show();
            Application.DoEvents();
            var list = editor.Controls.OfType<ListBox>().Single();
            Check(list.Items.Count == 11, "All clock elements available");
            Capture(editor, "editor-ui");
            NumericUpDown Field(string name) => editor.Controls.OfType<NumericUpDown>().Single(n => n.AccessibleName == name);
            var surface = editor.Controls.OfType<Panel>().Single().Controls.OfType<Panel>().Single();
            var initial = surface.Size;
            var normalSize = editor.Size;
            editor.Size = new(normalSize.Width + 200, normalSize.Height + 120);
            Application.DoEvents();
            Check(surface.Width > initial.Width && surface.Height > initial.Height, "Preview grows on resize");
            var enlarged = surface.Size;
            editor.WindowState = FormWindowState.Maximized;
            Application.DoEvents();
            Check(editor.MaximizeBox && editor.WindowState == FormWindowState.Maximized, "Placement maximizes");
            Check(Math.Abs(surface.Width - surface.Height * 16.0 / 9) < 1.5, "Maximized preview aspect ratio");
            Check(editor.Controls.Cast<Control>().All(c => editor.ClientRectangle.Contains(c.Bounds)), "Controls fit maximized");
            editor.WindowState = FormWindowState.Normal;
            Application.DoEvents();
            Check(surface.Size == enlarged && editor.Draft.Placements.Count == 0, "Restored preview and unchanged layout");
            var snap = editor.Controls.OfType<CheckBox>().Single(c => c.Text == "Snap to grid");
            snap.Checked = true;
            Field("Grid size").Value = 5;
            var origin = new PointF(surface.Width * .075f, (surface.Height - surface.Width * .85f / 531 * 140) / 2);
            float unit = surface.Width * .85f / 531;
            Point At(float x, float y) => Point.Round(new PointF(origin.X + x * unit, origin.Y + y * unit));
            void DragMouse(Point from, Point to)
            {
                void Send(string name, Point p) => typeof(Control).GetMethod(name,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                    .Invoke(surface, [new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0)]);
                Send("OnMouseDown", from);
                Send("OnMouseMove", to);
                Send("OnMouseUp", to);
            }
            DragMouse(At(105, 50), At(116, 69));
            Check(list.SelectedIndex == 1 && Field("Left").Value == 80 && Field("Top").Value == 20,
                "Drag selects and snaps second hour");
            DragMouse(At(150, 120), At(159, 129));
            Check(Field("Right").Value == 160 && Field("Bottom").Value == 130 &&
                Field("Left").Value == 80 && Field("Top").Value == 20, "Resize by corner");
            Field("Element scale").Value = 150;
            DragMouse(At(180, 75), At(191, 75));
            var resized = editor.Draft.Placements[Placement.Names[1]];
            Check(resized.Scale == 150 && Math.Abs(resized.Bounds().Right - 190) < .01f &&
                Math.Abs(resized.Bounds().Left - 60) < .01f, "Scaled edge snaps without moving its opposite");
            Capture(editor, "grid-ui");
            snap.Checked = false;
            Field("Global scale").Value = 200;
            list.SelectedIndex = 3;
            var center = new Point(surface.Width / 2, surface.Height / 2);
            DragMouse(center, new Point(center.X + 11, center.Y));
            Check(list.SelectedIndex == 4 && Math.Abs((float)Field("Left").Value - 238 - 11 / (unit * 2)) < .1f,
                "Free movement at double zoom");
            Field("Global scale").Value = 100;
            list.SelectedIndex = 0;
            snap.Checked = true;
            DragMouse(At(35, 50), At(35, 50));
            Check(!editor.Draft.Placements.ContainsKey(Placement.Names[0]), "Selecting leaves automatic placement intact");
            Field("Left").Value = 15;
            Field("Element scale").Value = 135;
            Check(editor.Draft.Placements[Placement.Names[0]].Scale == 135 && customized.Placements.Count == 0, "Draft isolation");
            Field("Right").Value = 12;
            Check(!((Button)editor.AcceptButton!).Enabled, "Reject inverted box");
            Field("Right").Value = 80;
            Field("Global scale").Value = 1;
            Field("Global scale").Value = 1000;
            Check(editor.Draft.GlobalScale == 1000, "Global zoom");
            var saved = SettingsService.Parse(System.Text.Json.JsonSerializer.Serialize(editor.Draft));
            Check(saved.SnapToGrid && saved.GridSize == 5 && !customized.SnapToGrid, "Grid preferences saved independently");
            Check(saved.Placements[Placement.Names[0]].Left == 15 && saved.GlobalScale == 1000, "Saved placement");
            editor.Controls.OfType<Button>().Single(b => b.Text.StartsWith("Reset all")).PerformClick();
            Check(editor.Draft.GlobalScale == 100 && editor.Draft.Placements.Count == 0, "Reset layout");
            editor.Size = normalSize;
            Application.DoEvents();
            Check(surface.Size == initial, "Return to original preview size");
            editor.Close();
        }
        form.Initialize();
        TestOpacity(form);
        using var process = Process.GetCurrentProcess();
        foreach (var size in new Size[] { new(1920,1080), new(3840,2160), new(1080,1920), new(3440,1440) })
        {
            var display = new DisplayInfo("test", "test", new Rectangle(new Point(-30000,-30000),size), false);
            var s = new ClockSettings();
            form.Apply(s, display);
            Application.DoEvents();
            Check(form.Bounds == display.Bounds, $"Actual {form.Bounds}, expected {display.Bounds}");
            form.Refresh();
            var cpu = process.TotalProcessorTime;
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) form.Refresh();
            process.Refresh();
            Console.WriteLine($"{size}: working set {process.WorkingSet64 / 1e6:F1} MB, private {process.PrivateMemorySize64 / 1e6:F1} MB, {(process.TotalProcessorTime-cpu).TotalMilliseconds/20:F2} ms CPU/paint, {watch.Elapsed.TotalMilliseconds/20:F2} ms/paint");
            s.Enabled = false;
            form.Apply(s, display);
            Check(!form.Visible, "Hide");
        }
        using var renderer = new ClockRenderer();
        using var bitmap = new Bitmap(800, 360);
        using var g = Graphics.FromImage(bitmap);
        var placed = customized with { Size = 100, Wear = 0, DateSize = 125, DateGap = 30,
            Foreground = "#FF0000", DateColor = "#00FF00" };
        placed.Placements[Placement.Names[0]] = new(0, 100, 70, 200);
        renderer.Draw(g, bitmap.Size, placed, now);
        Check(renderer.Defaults["Date"].Y == 130 && renderer.Defaults["Date"].Height == 31.25f, "Date size and gap");
        bitmap.Save(Path.Combine(AppContext.BaseDirectory, "placement.png"), ImageFormat.Png);
        using (var samples = new Bitmap(952, 840))
        using (var sampleCanvas = Graphics.FromImage(samples))
        using (var frame = new Bitmap(952, 280))
        using (var frameCanvas = Graphics.FromImage(frame))
        {
            var sample = new ClockSettings { Style = ClockStyle.SevenSegment, Size = 100,
            Brightness = 100, Glow = 0, FadeInMs = 0, FadeOutMs = 0,
            SegmentBackgroundGlow = 0, SegmentCornerSharpness = 100, SegmentTransparency = 100,
            Date = true, Weekday = true, DateFont = "Georgia", Foreground = "#FF4218", Wear = 90 };
            int Count(int x, int y, int w, int h, Func<Color, bool> condition)
            {
                int count = 0;
                for (int j = y; j < y + h; j++)
                    for (int i = x; i < x + w; i++)
                        if (condition(frame.GetPixel(i, j))) count++;
                return count;
            }
            int previousMarks = -1, datePixels = 0;
            for (int i = 0; i < 3; i++)
            {
                sample.InsideWear = i * 50;
                sample.AgeDate = i == 2;
                renderer.Draw(frameCanvas, frame.Size, sample, now.Date.AddHours(8).AddMinutes(8).AddSeconds(8));
                int marks = Count(40, 6, 60, 12, c => c.R < 230);
                Check(marks > previousMarks && (i != 0 || marks == 0), "Stronger wear inside lit bar");
                previousMarks = marks;
                int letters = Count(0, 224, 952, 50, c => c.R > 200);
                if (i == 0) datePixels = letters;
                Check(i == 2 ? letters < datePixels : letters == datePixels, "Date aging opt-in");
                sampleCanvas.DrawImageUnscaled(frame, 0, i * 280);
            }
            samples.Save(Path.Combine(AppContext.BaseDirectory, "aging.png"), ImageFormat.Png);
            sample.Wear = 0;
            renderer.Draw(frameCanvas, frame.Size, sample, now.Date);
            Check(Count(40, 30, 60, 50, c => c.R > 0) == 0, "No marks outside bars");
            sample.DateFont = "Missing DesktopClock test font";
            renderer.Draw(frameCanvas, frame.Size, sample, now.Date);
            Check(Count(0, 224, 952, 50, c => c.R > 200) > 0, "Missing date font fallback");
        }
        var transition = new ClockSettings { Style = ClockStyle.SevenSegment, Size = 100,
            Foreground = "#FFFFFF", Brightness = 100, Glow = 0, FadeInMs = 400, FadeOutMs = 200,
            Wear = 0, InsideWear = 0, SegmentCornerSharpness = 100, SegmentTransparency = 100 };
        var boundary = now.Date.AddSeconds(2);
        var digits = new Size(476, 100);
        renderer.Draw(g, digits, transition, boundary.AddMilliseconds(100));
        Check(bitmap.GetPixel(441, 6).R is >= 62 and <= 65, "New bar at quarter power");
        Check(bitmap.GetPixel(464, 72).R is >= 62 and <= 65, "Old bar at quarter power");
        Check(ClockMotion.At(boundary.AddMilliseconds(400), transition).NextDelay == 600, "Idle after fade");
        transition.Seconds = false;
        Check(ClockMotion.At(boundary, transition).NextDelay == 58000, "Minute timer");
        transition.Flicker = 100;
        Check(Enumerable.Range(0, 120).Any(i => ClockMotion.At(boundary.AddMilliseconds(i * 10), transition).Dip > 0),
            "Flicker occurs");
        var flip = new ClockSettings { Style = ClockStyle.RetroFlip, FlipSpeed = 50, Size = 100 };
        Check(ClockMotion.At(boundary.AddMilliseconds(225), flip).Flip == 0.5f, "Flip midpoint");
        using (var frames = new Bitmap(476, 500))
        using (var canvas = Graphics.FromImage(frames))
        {
            for (int i = 0; i < 5; i++)
            {
                var sample = i == 0 ? new ClockSettings { Style = ClockStyle.SevenSegment,
                    Wear = 90, Glow = 45, Foreground = "#FF4510" } : flip;
                renderer.Draw(g, digits, sample, now.Date.AddMinutes(1).AddMilliseconds(i * 110));
                canvas.DrawImage(bitmap, new Rectangle(0, i * 100, 476, 100), 0, 0, 476, 100, GraphicsUnit.Pixel);
            }

            frames.Save(Path.Combine(AppContext.BaseDirectory, "effects.png"), ImageFormat.Png);
        }
        var colors = new ClockSettings
        {
            Style = ClockStyle.SevenSegment, Size = 85, Foreground = "#FF0000", Brightness = 100,
            Glow = 0, FadeInMs = 0, FadeOutMs = 0, Wear = 0, InsideWear = 0,
            SegmentCornerSharpness = 100,
            SegmentColor = "#0000FF", FlipCardColor = "#00FF00",
            SegmentTransparency = 50, FlipTransparency = 50,
            SegmentBackgroundGlow = 100, FlipBackgroundGlow = 100
        };
        var one = now.Date.AddHours(11);
        var area = new Size(560, 200);
        renderer.Draw(g, area, colors, one);
        Check(bitmap.GetPixel(54, 75).B == 127 && bitmap.GetPixel(46, 75).B > 0, "Blue inactive bar and halo");
        colors.Glow = 100;
        renderer.Draw(g, area, colors, one);
        Check(bitmap.GetPixel(94, 57).R > 0, "Lit halo crosses the inactive top bar");
        colors.Style = ClockStyle.RetroFlip;
        colors.Glow = 0;
        renderer.Draw(g, area, colors, one);
        Check(bitmap.GetPixel(54, 75).G == 127 && bitmap.GetPixel(41, 75).G > 0, "Green card and halo");
        var red = new ClockSettings { Style = ClockStyle.SevenSegment, Foreground = "#800000",
            Glow = 100, SegmentTransparency = 90, Size = 96 };
        renderer.Draw(g, bitmap.Size, red, now.Date.AddHours(21).AddMinutes(8).AddSeconds(29));
        bitmap.Save(Path.Combine(AppContext.BaseDirectory, "led-red.png"), ImageFormat.Png);
        foreach (var style in new[] { ClockStyle.SevenSegment, ClockStyle.RetroFlip })
        {
            var optionsUnderTest = new ClockSettings { Style = style, Size = 100, Foreground = "#FFFFFF",
                Brightness = 100, Glow = 0, FadeInMs = 0, FadeOutMs = 0, Wear = 0, InsideWear = 0,
                SegmentCornerSharpness = 100, SegmentBackgroundGlow = 0 };
            foreach (int percent in new[] { 0, 50, 100 })
            {
                if (style == ClockStyle.SevenSegment) optionsUnderTest.SegmentTransparency = percent;
                else optionsUnderTest.FlipTransparency = percent;
                renderer.Draw(g, new Size(476, 100), optionsUnderTest, now.Date.AddHours(11));
                Check(bitmap.GetPixel(12, 24).R == 255 * (100 - percent) / 100, $"{style} background");
                Check(((SolidBrush)renderer.Ink).Color.R == 255, "Active digit brightness");
            }
        }
        using var sheet = new Bitmap(800, 4 * 360);
        using var output = Graphics.FromImage(sheet);
        foreach (var style in Enum.GetValues<ClockStyle>())
        {
            var s = new ClockSettings { Style = style, Glow = 85, Foreground = "#01B7CB",
                SegmentBackgroundGlow = 20, FlipBackgroundGlow = 35 };
            renderer.Draw(g, bitmap.Size, s, now);
            output.DrawImageUnscaled(bitmap, 0, (int)style * 360);
            if (style is ClockStyle.SevenSegment or ClockStyle.RetroFlip)
            {
                s.Glow = 0;
                s.Size = 85;
                var testSize = new Size(560, 200);
                renderer.Draw(g, testSize, s, now.Date.AddHours(11));
                int sample = style == ClockStyle.SevenSegment ? 46 : 41;
                Check(bitmap.GetPixel(sample, 75).B > 0, "Background glow");
                s.SegmentTransparency = s.FlipTransparency = 100;
                renderer.Draw(g, testSize, s, now.Date.AddHours(11));
                Check(bitmap.GetPixel(sample, 75).B == 0, "Transparent background");
            }
        }
        sheet.Save(Path.Combine(AppContext.BaseDirectory, "glow.png"), ImageFormat.Png);
        int before = GetGuiResources(process.Handle, 0);
        for (int i = 0; i < 400; i++)
        {
            var s = new ClockSettings { Style = (ClockStyle)(i % 4), Shift = true,
                FadeInMs = 300, FadeOutMs = 200, FlipSpeed = 45, Flicker = 35, Wear = 30,
                Glow = i < 4 ? 0 : 70, FlipBackgroundGlow = 20, SegmentBackgroundGlow = 15,
                Weekday = true, Date = true, Use24Hour = i % 8 >= 4, Seconds = i % 16 < 8 };
            renderer.Draw(g, bitmap.Size, s, now.AddSeconds(i).AddMilliseconds(i < 4 ? 0 : 150));
            if (i < 4) output.DrawImageUnscaled(bitmap, 0, i * 360);
        }
        int delta = GetGuiResources(process.Handle, 0) - before;
        Console.WriteLine($"GDI object delta after 400 renders: {delta}");
        Check(delta < 10, "GDI growth");
        sheet.Save(Path.Combine(AppContext.BaseDirectory, "styles.png"), ImageFormat.Png);
        Console.WriteLine("Passed");
    }
}
