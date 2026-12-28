using Microsoft.Win32;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DesktopClock;

sealed partial class ClockApplicationContext : ApplicationContext
{
    ClockSettings settings;
    readonly Action<ClockSettings> persist;
    readonly ClockForm clock;
    readonly WidgetSources sources;
    event Action? DataChanged;
    internal ContextMenuStrip TrayMenu { get; } = new();
    readonly NotifyIcon tray = new();
    readonly System.Windows.Forms.Timer save = new() { Interval = 400 };
    readonly System.Windows.Forms.Timer reconnect = new() { Interval = 700 };
    readonly System.Windows.Forms.Timer instances = new() { Interval = 2000 };
    DisplayInfo[] screens = [];
    readonly string? instanceId;
    Mutex? displayLease;
    string? leasedDisplay;
    string? iconState;
    readonly Dictionary<string, Icon> icons = new();
    static readonly string[] Styles = ["Modern Minimal", "Seven Segment LED", "Retro Flip Clock", "Thin Minimal"];
    static readonly string[] Colors = ["White", "Green", "Red", "Amber", "Blue", "Cyan"];
    static readonly string[] Values = ["#FFFFFF", "#00FF66", "#FF3636", "#FFB000", "#388BFF", "#00FFFF"];

    public ClockApplicationContext() : this(ClockInstances.Default) { }

    public ClockApplicationContext(string id) : this(SettingsService.Load(id), s => SettingsService.Save(s, id),
        instanceId: id) { }

    internal ClockApplicationContext(ClockSettings initial, Action<ClockSettings> persist,
        Func<DisplayInfo[]>? readDisplays = null, Action<string>? launchTarget = null, string? instanceId = null)
    {
        this.instanceId = instanceId;
        this.readDisplays = readDisplays ?? DisplayService.Read;
        this.launchTarget = launchTarget ?? OpenTarget;
        settings = initial;
        this.persist = persist;
        clock = new(HideOrDismiss);
        clock.Initialize();
        clock.TileClick += TileClick;
        clock.TaskActivated += () => FinishDismiss(false);
        clock.MenuRequested += ShowDashboardMenu;
        clock.TransparencyFailed += Warn;
        sources = new(clock, changed =>
        {
            if (changed && clock.Visible) clock.RefreshTime();
            DataChanged?.Invoke();
        });
        tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();
        icons[""] = tray.Icon;
        tray.Text = "Desktop Clock";
        tray.ContextMenuStrip = TrayMenu;
        tray.DoubleClick += (_, _) => Toggle();
        tray.Visible = true;
        TrayMenu.Opening += (_, e) => { BuildMenu(TrayMenu); e.Cancel = false; };
        save.Tick += (_, _) => Save();
        reconnect.Tick += (_, _) => { reconnect.Stop(); Detect(); };
        SystemEvents.DisplaySettingsChanged += DisplaysChanged;
        SystemEvents.PowerModeChanged += PowerChanged;
        SystemEvents.TimeChanged += TimeChanged;
        clock.HotkeyPressed += () => { if (settings.Dashboard) ToggleSummon(); else Toggle(); };
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            settings.Startup = key?.GetValue(ClockInstances.StartupName(instanceId ?? ClockInstances.Default)) is string;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Warn("Could not read Windows startup settings.");
        }
        Detect();
        if (instanceId != null)
        {
            instances.Tick += (_, _) => RefreshInstances();
            instances.Start();
            RefreshInstances();
        }
        if (settings.Dashboard)
        {
            if (!clock.SetHotkey(settings.SummonKey)) Warn("Summon key unavailable. Choose another key in Dashboard settings.");
        }
        else if (settings.Hotkey) SetHotkey(true);
    }

    void Post(Action action)
    {
        try { clock.BeginInvoke(action); }
        catch (InvalidOperationException) when (clock.Disposing || clock.IsDisposed) { }
    }

    public void RequestSettings() => Post(() =>
    {
        if (TrayMenu.Visible) TrayMenu.Close();
        if (DashboardMenu.Visible) DashboardMenu.Close();
        Dismiss(false);
        OpenSettings();
    });
    void TimeChanged(object? sender, EventArgs e) => Post(clock.RefreshTime);
    void PowerChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) DisplaysChanged(sender, e);
    }
    void DisplaysChanged(object? sender, EventArgs e) => Post(() =>
    {
        Detect();
        reconnect.Stop();
        reconnect.Start();
    });

    readonly Func<DisplayInfo[]> readDisplays;
    internal void Detect()
    {
        Dismiss(false);
        screens = readDisplays();
        var previous = settings.Display;
        DisplayService.Resolve(screens, settings);
        if (instanceId != null && settings.Display != null && !HasDisplay(settings.Display) && !Claim(settings.Display))
            Warn("This clock's display is already used by another Desktop Clock. Select an unused display.");
        Apply();
        if (previous != settings.Display) ScheduleSave();
    }

    void Apply()
    {
        var display = ResolveDisplay(settings);
        clock.Apply(settings, display, clock.Summoned);
        sources.Configure(clock.Visible || dialog != null || managing ? settings.Widgets : null);
        tray.Text = display == null ? "Desktop Clock · Display unavailable or in use" :
            $"Desktop Clock · {display.Name}"[..Math.Min(63, $"Desktop Clock · {display.Name}".Length)];
        UpdateSettings();
    }

    bool HasDisplay(string id) => string.Equals(leasedDisplay, id, StringComparison.OrdinalIgnoreCase);

    internal DisplayInfo? ResolveDisplay(ClockSettings options)
    {
        var display = DisplayService.Resolve(screens, options);
        return instanceId != null && display != null && !HasDisplay(display.Id) ? null : display;
    }

    bool Claim(string id)
    {
        if (HasDisplay(id)) return true;
        var next = ClockInstances.ClaimDisplay(id);
        if (next == null) return false;
        ClockInstances.ReleaseDisplay(displayLease);
        displayLease = next;
        leasedDisplay = id;
        return true;
    }

    bool Available(string id)
    {
        if (instanceId == null || HasDisplay(id)) return true;
        var probe = ClockInstances.ClaimDisplay(id);
        if (probe == null) return false;
        ClockInstances.ReleaseDisplay(probe);
        return true;
    }

    void SelectDisplay(DisplayInfo display)
    {
        if (instanceId != null && !Claim(display.Id))
        {
            Warn("That display already has a Desktop Clock. Choose another display.");
            UpdateSettings();
            return;
        }
        Change(s => s.Display = display.Id);
        RefreshInstances();
    }

    void RefreshInstances()
    {
        if (instanceId == null) return;
        if (settings.Display != null && !HasDisplay(settings.Display) && Claim(settings.Display)) Apply();
        try
        {
            int count = SettingsService.Profiles().Count(id => id == instanceId || ClockInstances.Running(id));
            var display = screens.FirstOrDefault(d => string.Equals(d.Id, settings.Display, StringComparison.OrdinalIgnoreCase));
            string label = display?.Name.Split(' ')[0] ?? "?";
            string number = new(label.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
            string state = count > 1 ? number.Length == 0 ? "?" : number : "";
            if (state == iconState) return;
            iconState = state;
            if (!icons.TryGetValue(state, out var next))
                icons[state] = next = NumberedIcon(icons[""], state);
            tray.Icon = next;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Warn("Could not read clock instances. " + e.Message);
        }
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(nint icon);

    static Icon NumberedIcon(Icon source, string number)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.DrawIcon(source, new Rectangle(0, 0, 32, 32));
            graphics.FillEllipse(Brushes.DodgerBlue, 12, 12, 20, 20);
            using var font = new Font(SystemFonts.DefaultFont.FontFamily, number.Length > 1 ? 9 : 12, FontStyle.Bold, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            graphics.DrawString(number, font, Brushes.White, new RectangleF(12, 12, 20, 20), format);
        }
        nint handle = bitmap.GetHicon();
        try { using var icon = Icon.FromHandle(handle); return (Icon)icon.Clone(); }
        finally { DestroyIcon(handle); }
    }

    void OpenClockOn(DisplayInfo display)
    {
        if (HasDisplay(display.Id) || !Available(display.Id))
        {
            Warn("That display already has a Desktop Clock.");
            return;
        }
        try
        {
            string? existing = SettingsService.Profiles().FirstOrDefault(id =>
                id != instanceId && !ClockInstances.Running(id) &&
                string.Equals(SettingsService.Load(id).Display, display.Id, StringComparison.OrdinalIgnoreCase));
            string id = existing ?? Guid.NewGuid().ToString("N");
            if (existing == null) SettingsService.Save(new ClockSettings { Display = display.Id }, id);
            var start = new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = false };
            start.ArgumentList.Add("--instance");
            start.ArgumentList.Add(id);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("The new clock did not start.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Warn("Could not open a clock on that display. " + e.Message);
        }
    }

    void Change(Action<ClockSettings> change)
    {
        change(settings);
        Apply();
        ScheduleSave();
    }

    void ScheduleSave() { save.Stop(); save.Start(); }

    void Save()
    {
        save.Stop();
        try { persist(settings); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Warn("Could not save your settings. " + e.Message);
        }
    }

    void Warn(string message) => tray.ShowBalloonTip(4000, "Desktop Clock", message, ToolTipIcon.Warning);
    void Toggle()
    {
        if (clock.Summoned) Dismiss(true);
        else Change(s => s.Enabled = !s.Enabled);
    }

    void BuildMenu(ContextMenuStrip menu, int tile = TileStrip.Empty)
    {
        var items = menu.Items;
        while (items.Count > 0) items[0].Dispose();
        static ToolStripMenuItem Add(ToolStripItemCollection parent, string title, Action? action = null, bool check = false)
        {
            var item = new ToolStripMenuItem(title) { Checked = check };
            if (action != null) item.Click += (_, _) => action();
            parent.Add(item);
            return item;
        }
        void Edit(Action action) => Post(() => { Dismiss(false); action(); });
        if (settings.Dashboard)
        {
            if (tile >= 0)
            {
                var shortcut = settings.Shortcuts[tile];
                Add(items, "Open", () => Post(() => Launch(shortcut)));
                Add(items, "Edit shortcut…", () => Edit(() => EditShortcut(tile)));
                Add(items, "Remove shortcut…", () => Edit(() => RemoveShortcut(shortcut)));
                items.Add(new ToolStripSeparator());
            }
            Add(items, "+ Add shortcut…", () => Edit(() => EditShortcut(-1)));
            Add(items, clock.Summoned ? "Dismiss dashboard" : "Summon dashboard", () => Post(ToggleSummon));
        }
        Add(items, "Task panels…", () => Edit(() => OpenTasks(null)));
        Add(items, "Dashboard…", () => Edit(OpenDashboard));
        if (!clock.Summoned) Add(items, "Show clock", Toggle, settings.Enabled);
        var displays = Add(items, "Select display").DropDownItems;
        foreach (var d in screens)
        {
            var item = Add(displays, d.Name, () => SelectDisplay(d), settings.Display == d.Id);
            item.Enabled = Available(d.Id);
        }
        if (!screens.Any(d => d.Id == settings.Display))
            Add(displays, "Selected display unavailable").Enabled = false;
        if (instanceId != null)
        {
            var addClock = Add(items, "Add clock on display").DropDownItems;
            foreach (var d in screens)
            {
                var item = Add(addClock, d.Name, () => OpenClockOn(d));
                item.Enabled = !HasDisplay(d.Id) && Available(d.Id);
            }
            Add(items, "Identify displays", () => Post(() =>
            {
                foreach (var display in screens) new IdentifyDisplay(display).Show();
            }));
        }
        var styles = Add(items, "Clock style").DropDownItems;
        foreach (var style in Enum.GetValues<ClockStyle>())
            Add(styles, Styles[(int)style], () => Change(s => s.Style = style), settings.Style == style);
        foreach (bool foreground in new[] { true, false })
        {
            var colors = Add(items, foreground ? "Clock color" : "Background color").DropDownItems;
            var current = foreground ? settings.Foreground : settings.Background;
            foreach (var i in Enumerable.Range(0, Values.Length).Append(-1))
            {
                string value = i == -1 ? "#000000" : Values[i];
                Add(colors, i == -1 ? "Black" : Colors[i], () => SetColor(foreground, value), current == value);
            }
            Add(colors, "Custom…", () => Edit(() => PickColor(foreground)), current != "#000000" && !Values.Contains(current));
        }
        Add(items, "Show seconds", () => Change(s => s.Seconds = !s.Seconds), settings.Seconds);
        Add(items, "Show date", () => Change(s => s.Date = !s.Date), settings.Date);
        if (!settings.Dashboard)
        {
            Add(items, "Always on top", () => Change(s => s.TopMost = !s.TopMost), settings.TopMost);
            Add(items, "Visibility hotkey…", () => Edit(ChooseVisibilityKey));
        }
        items.Add(new ToolStripSeparator());
        // Let the tray menu finish closing before the dialog takes focus.
        Add(items, "Settings…", RequestSettings);
        Add(items, "Mods…", () => Edit(() => OpenMods(dialog)));
        Add(items, "Layout editor…", () => Edit(() => OpenPlacement(dialog)));
        Add(items, "Help…", () => Edit(() => ClockHelp.Open(dialog, settings.Dashboard ? "Dashboard" : "Getting started")));
        Add(items, "Help for AI assistants…", () => Edit(() => ClockHelp.Open(dialog, "AI assistant guide")));
        Add(items, "Start with Windows", () => SetStartup(!settings.Startup), settings.Startup);
        if (menu != TrayMenu) Add(items, "Hide dashboard", () => Post(() => { Dismiss(false); Change(s => s.Enabled = false); }));
        Add(items, "Exit", () => Post(ExitThread));
    }

    void SetColor(bool foreground, string value) => Change(s =>
    {
        if (foreground) s.Foreground = value;
        else s.Background = value;
    });

    void PickColor(bool foreground) => PickColor(foreground ? settings.Foreground : settings.Background,
        value => SetColor(foreground, value));

    void PickColor(string initial, Action<string> apply)
    {
        using var picker = new ColorDialog { FullOpen = true,
            Color = ColorTranslator.FromHtml(initial) };
        if (picker.ShowDialog(Form.ActiveForm) == DialogResult.OK)
            apply($"#{picker.Color.ToArgb() & 0xFFFFFF:X6}");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
            SystemEvents.PowerModeChanged -= PowerChanged;
            SystemEvents.TimeChanged -= TimeChanged;
            if (save.Enabled) Save();
            save.Dispose();
            reconnect.Dispose();
            instances.Dispose();
            sources.Dispose();
            dialog?.Close();
            tray.Visible = false;
            tray.Dispose();
            foreach (var icon in icons.Values) icon.Dispose();
            TrayMenu.Dispose();
            DashboardMenu.Dispose();
            clock.SetHotkey(false);
            clock.Dispose();
            ClockInstances.ReleaseDisplay(displayLease);
        }
        base.Dispose(disposing);
    }
}
