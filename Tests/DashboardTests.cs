using DesktopClock;
using System.Runtime.InteropServices;
using System.Text.Json;

static partial class Tests
{
    [DllImport("user32.dll")]
    static extern nint SendMessage(nint hwnd, int message, nint wParam, nint lParam);

    static void TestDashboard(Action<Form,string> capture)
    {
        var old = SettingsService.Parse("""{"TopMost":true,"SummonKey":5,"SummonOpacity":0,"Shortcuts":[null,{}]}""");
        Check(!old.Dashboard && old.TopMost && old.SummonKey == DashboardKey.Default &&
            old.SummonOpacity == 1 && old.Shortcuts.Count == 0, "Dashboard defaults");
        Check(old.TileAppearance.Fill == "#FFFFFF" && old.TileAppearance.Opacity == 0
            && old.TileAppearance.BorderWidth == 0, "Factory shortcut appearance defaults");
        Check(!DashboardKey.Valid(Keys.K) && !DashboardKey.Valid(Keys.Alt | Keys.F4)
            && !ShortcutTile.Valid("javascript:alert(0)") && !ShortcutTile.Valid("test.exe"), "Reject invalid targets and keys");
        var s = new ClockSettings { Dashboard = true, TopMost = true, BackgroundOpacity = 0,
            SummonAnimation = new(Enabled: false),
            SummonKey = Keys.Control | Keys.Alt | Keys.Shift | Keys.F9,
            Shortcuts = [new("Clock", Application.ExecutablePath), new("Site", "https://example.org")] };
        var saved = SettingsService.Parse(JsonSerializer.Serialize(s));
        Check(saved.SummonKey == s.SummonKey && saved.Shortcuts.SequenceEqual(s.Shortcuts), "Shortcut round trip");
        var strip = new TileStrip();
        var size = new Size(800, 480);
        strip.Arrange(s, false, size, 96, 0);
        Check(strip.Hit(new(400, 410)) == 1 && strip.Hit(new(508, 410)) == TileStrip.Add, "Tile and add hit tests");
        using (var picture = new Bitmap(800, 480))
        using (var g = Graphics.FromImage(picture))
        using (var renderer = new ClockRenderer())
        {
            renderer.Draw(g, size, s with { BackgroundOpacity = 75 }, DateTime.Now);
            strip.Draw(g);
            picture.Save(Path.Combine(AppContext.BaseDirectory, "dashboard.png"), System.Drawing.Imaging.ImageFormat.Png);
        }
        saved.Shortcuts.AddRange(Enumerable.Repeat(saved.Shortcuts[0], 10));
        strip.Arrange(saved, true, size, 96, 0);
        strip.Turn(1);
        strip.Arrange(saved, true, size, 96, 0);
        Check(strip.Hit(new(292, 410)) == 5, "Tile paging");
        saved.TilesOnSummonOnly = true;
        strip.Arrange(saved, false, size, 96, 0);
        Check(strip.Hit(new(292, 410)) == TileStrip.Empty, "Summon only");
        strip.Clear();
        TestTileEditing(s, capture);

        var display = new DisplayInfo("dashboard", "test", new(-20000, -20000, 800, 480), true);
        string launched = "";
        using var context = new ClockApplicationContext(s, _ => {}, () => [display], path => launched = path);
        var clock = Application.OpenForms.OfType<ClockForm>().Single();
        void Hotkey() => SendMessage(clock.Handle, 0x312, 1, 0);
        void Click(int x, int y)
        {
            SendMessage(clock.Handle, 0x201, 1, x | (y << 16));
            SendMessage(clock.Handle, 0x202, 0, x | (y << 16));
        }
        Check(!clock.TopMost && !clock.Summoned, "Desktop priority");
        Hotkey();
        Check(clock.Summoned && clock.TopMost && s.BackgroundOpacity == 0, "Temporary summon");
        Click(10, 10);
        Check(!clock.Summoned && !clock.TopMost && clock.Visible && launched == "", "Outside dismissal");
        Hotkey();
        var layout = new TileStrip();
        layout.Arrange(s, true, size, clock.DeviceDpi, 0);
        Point Center(int id) => Enumerable.Range(0,800).Select(x => new Point(x, 420)).First(p => layout.Hit(p) == id) + new Size(20,0);
        var tile = Center(0);
        SendMessage(clock.Handle, 0x205, 0, tile.X | (tile.Y << 16));
        Application.DoEvents();
        Check(clock.Summoned && context.DashboardMenu.Visible &&
            context.DashboardMenu.Items.Cast<ToolStripItem>().Any(item => item.Text == "Edit shortcut…"), "Shortcut menu");
        context.DashboardMenu.Close();
        SendMessage(clock.Handle, 0x205, 0, 0);
        Application.DoEvents();
        Check(clock.Summoned && context.DashboardMenu.Visible &&
            !context.DashboardMenu.Items.Cast<ToolStripItem>().Any(item => item.Text == "Edit shortcut…"), "Background menu");
        context.DashboardMenu.Close();
        Click(tile.X, tile.Y);
        Check(launched == s.Shortcuts[0].Target && !clock.Summoned, "Launch and dismiss");
        Hotkey();
        Hotkey();
        Check(!clock.Summoned && !clock.TopMost, "Hotkey dismissal");
        void Dialog(string title, string topic, Action show)
        {
            bool opened = false;
            using var timer = new System.Windows.Forms.Timer { Interval = 100 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var window = Application.OpenForms.Cast<Form>().Single(f => f.Text == title);
                capture(window, title);
                CheckHelp(window, topic);
                opened = true;
                window.Close();
            };
            timer.Start();
            show();
            Application.DoEvents();
            Check(opened, title);
        }
        var plus = Center(TileStrip.Add);
        layout.Clear();
        Dialog("Add shortcut", "Shortcut tiles", () => Click(plus.X,plus.Y));
        var menu = context.TrayMenu;
        menu.Show(Cursor.Position);
        Dialog("Dashboard settings", "Dashboard", () => menu.Items.Cast<ToolStripItem>().Single(i => i.Text == "Dashboard…").PerformClick());
        s.Enabled = false;
        s.SummonAnimation = new(FadeIn: 40, FadeOut: 60, BackgroundFade: 80, Stagger: 15);
        clock.Apply(s, display);
        Hotkey();
        Check(clock.Visible && clock.TopMost && !s.Enabled, "Summon from hidden");
        SendMessage(clock.Handle, 0x112, 0xF060, 0); // WM_SYSCOMMAND / SC_CLOSE (Alt+F4)
        Check(clock.Summoned, "Dismissal waits for fade");
        for (int i = 0; i < 50 && clock.Summoned; i++) { Thread.Sleep(15); Application.DoEvents(); }
        Check(!clock.Visible && !clock.Summoned && !s.Enabled && !clock.IsDisposed,
            $"Close returns to hidden: visible={clock.Visible}, summoned={clock.Summoned}, enabled={s.Enabled}, disposed={clock.IsDisposed}");
        Console.WriteLine("Passed Dashboard controls, tile launching, opacity, paging and dismissal");
    }

    static void TestTileEditing(ClockSettings original, Action<Form,string> capture)
    {
        var s = original with { TilesOnSummonOnly = true, TopMost = false, TileAppearance = TileStyle.Presets["Retro LED"] };
        var key = s.Shortcuts[0].Key;
        var frame = new TileFrame(new(Stagger: 30, FadeIn: 100, Easing: "Linear"), 50);
        Check(frame.Tile(0) == .5f && frame.Tile(2) == 0 && !frame.Done(3), "Stagger and easing");
        var interrupted = new TileFrame(frame.Motion, 60, true, 50);
        Check(interrupted.Tile(0) == .25f && interrupted.Tile(2) == 0, "Early dismissal never flashes delayed tiles");
        using (var style = new TileStyleEditor(s.TileAppearance, new()))
        {
            style.Show();
            Application.DoEvents();
            capture(style, "tile-design");
            var tabs = style.Controls.OfType<TabControl>().Single();
            tabs.SelectedIndex = tabs.TabCount - 1;
            tabs.SelectedTab!.Controls.OfType<NumericUpDown>().Single(n => n.AccessibleName == "Delay per tile (ms)").Value = 40;
            Check(style.Motion.Stagger == 40, "Animation controls");
            capture(style, "tile-animation");
            CheckHelp(style, "Tile appearance and motion");
            style.Close();
        }
        using var editor = new PlacementForm(s, new Size(800, 480), _ => {});
        editor.Show();
        Application.DoEvents();
        var list = editor.Controls.OfType<ListBox>().Single();
        var surface = editor.Controls.OfType<Panel>().Single().Controls.OfType<Panel>().Single();
        Check(list.Items.Contains(key) && list.Items.Contains(ShortcutTile.AddKey), "Shortcut layers");
        void Drag(Point start, Point end)
        {
            void Mouse(string name, Point p) => typeof(Control).GetMethod(name,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(surface, [new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0)]);
            Mouse("OnMouseDown", start);
            Mouse("OnMouseMove", end);
            Mouse("OnMouseUp", end);
        }
        float k = surface.Width / 800f;
        Point At(int x, int y) => new((int)Math.Round(x * k), (int)Math.Round(y * k));
        Drag(At(292,411), At(170,90));
        Check((string)list.SelectedItem! == key && editor.Draft.Placements.ContainsKey(key), "Drag shortcut");
        var before = editor.Draft.Placements[key];
        Drag(At(219,139), At(269,159));
        var after = editor.Draft.Placements[key];
        Check(after.Right > before.Right && after.Bottom > before.Bottom && after.Left == before.Left, "Resize shortcut");
        capture(editor, "tile-layout");
        var saved = SettingsService.Parse(JsonSerializer.Serialize(editor.Draft));
        Check(saved.Placements[key] == after && saved.TileAppearance == s.TileAppearance, "Persist placement and style");
        using var bmp = new Bitmap(800,480);
        using var graphics = Graphics.FromImage(bmp);
        using var renderer = new ClockRenderer();
        var strip = new TileStrip();
        strip.Arrange(saved, true, bmp.Size, 96, 0);
        renderer.Draw(graphics, bmp.Size, saved, DateTime.Now);
        strip.Draw(graphics, renderer);
        Check(strip.Hit(new(245,130)) == 0 && strip.Hit(new(292,411)) == TileStrip.Empty, "Hit testing follows custom position");
        strip.Clear();
        editor.Controls.OfType<Button>().Single(b => b.Text == "Reset element").PerformClick();
        Check(!editor.Draft.Placements.ContainsKey(key), "Reset shortcut");
        editor.Controls.OfType<Button>().Single(b => b.Text == "Undo").PerformClick();
        Check(editor.Draft.Placements[key] == after && s.Placements.Count == 0, "Undo and independent draft");
        var zoom = editor.Controls.OfType<NumericUpDown>().Single(n => n.AccessibleName == "Global scale");
        var undo = editor.Controls.OfType<Button>().Single(b => b.Text == "Undo");
        for (int i = 0; i < PlacementForm.HistoryLimit + 2; i++) zoom.Value++;
        for (int i = 0; i < PlacementForm.HistoryLimit; i++) undo.PerformClick();
        Check(!undo.Enabled && zoom.Value == 102, "Undo history drops only the oldest edits");
        editor.Close();
        saved.Shortcuts[0] = saved.Shortcuts[0] with { Name = "Renamed", Appearance = TileStyle.Presets["Industrial"],
            IconPath = Path.Combine(AppContext.BaseDirectory, "dashboard.png") };
        for (int i = 0; i < 10; i++) saved.Shortcuts.Add(new("Extra", Application.ExecutablePath));
        var loaded = SettingsService.Parse(JsonSerializer.Serialize(saved));
        Check(loaded.Shortcuts[0] == saved.Shortcuts[0] && loaded.Placements.ContainsKey(loaded.Shortcuts[0].Key),
            "Custom icon, style and placement survive a rename");
        strip.Arrange(loaded, true, bmp.Size, 96, 0);
        strip.Turn(1);
        strip.Arrange(loaded, true, bmp.Size, 96, 0);
        strip.Draw(graphics, renderer);
        Check(strip.Hit(new(245,130)) == 0 && strip.Visible(loaded.Shortcuts[5].Key), "Pinned tile on second page");
        strip.Clear();
    }
}
