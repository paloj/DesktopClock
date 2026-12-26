using Microsoft.Win32;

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
    DisplayInfo[] screens = [];
    static readonly string[] Styles = ["Modern Minimal", "Seven Segment LED", "Retro Flip Clock", "Thin Minimal"];
    static readonly string[] Colors = ["White", "Green", "Red", "Amber", "Blue", "Cyan"];
    static readonly string[] Values = ["#FFFFFF", "#00FF66", "#FF3636", "#FFB000", "#388BFF", "#00FFFF"];

    public ClockApplicationContext() : this(SettingsService.Load(), SettingsService.Save) { }

    internal ClockApplicationContext(ClockSettings initial, Action<ClockSettings> persist,
        Func<DisplayInfo[]>? readDisplays = null, Action<string>? launchTarget = null)
    {
        this.readDisplays = readDisplays ?? DisplayService.Read;
        this.launchTarget = launchTarget ?? OpenTarget;
        settings = initial;
        this.persist = persist;
        clock = new(HideOrDismiss);
        clock.Initialize();
        clock.TileClick += TileClick;
        clock.MenuRequested += ShowDashboardMenu;
        clock.TransparencyFailed += Warn;
        sources = new(clock, changed =>
        {
            if (changed && clock.Visible) clock.RefreshTime();
            DataChanged?.Invoke();
        });
        tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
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
            settings.Startup = key?.GetValue("DesktopClock") is string;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Warn("Could not read Windows startup settings.");
        }
        Detect();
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
    void Detect()
    {
        Dismiss(false);
        screens = readDisplays();
        var previous = settings.Display;
        Apply();
        if (previous != settings.Display) ScheduleSave();
    }

    void Apply()
    {
        var display = DisplayService.Resolve(screens, settings);
        clock.Apply(settings, display, clock.Summoned);
        sources.Configure(clock.Visible || dialog != null || managing ? settings.Widgets : null);
        tray.Text = display == null ? "Desktop Clock · Display unavailable" : "Desktop Clock";
        UpdateSettings();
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
        Add(items, "Dashboard…", () => Edit(OpenDashboard));
        if (!clock.Summoned) Add(items, "Show clock", Toggle, settings.Enabled);
        var displays = Add(items, "Select display").DropDownItems;
        foreach (var d in screens)
            Add(displays, d.Name, () => Change(s => s.Display = d.Id), settings.Display == d.Id);
        if (!screens.Any(d => d.Id == settings.Display))
            Add(displays, "Selected display unavailable").Enabled = false;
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
            Add(items, "Always on top", () => Change(s => s.TopMost = !s.TopMost), settings.TopMost);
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
            sources.Dispose();
            dialog?.Close();
            tray.Visible = false;
            tray.Icon?.Dispose();
            tray.Dispose();
            TrayMenu.Dispose();
            DashboardMenu.Dispose();
            clock.SetHotkey(false);
            clock.Dispose();
        }
        base.Dispose(disposing);
    }
}
