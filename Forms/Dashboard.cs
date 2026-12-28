using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DesktopClock;

sealed partial class ClockForm
{
    readonly TileStrip tiles = new();
    public bool Summoned { get; private set; }
    bool DesktopMode => settings.Dashboard && !Summoned;
    public event Action<int>? TileClick;
    public event Action<Point, int>? MenuRequested;
    int? pressed;

    void ArrangeTiles() => tiles.Arrange(settings, Summoned, ClientSize, DeviceDpi,
        Math.Max(0, Bounds.Bottom - Screen.FromHandle(Handle).WorkingArea.Bottom));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (HoverTask(e.Location) || !settings.Dashboard) return;
        int hit = tiles.Hit(e.Location);
        if (!tiles.Hover(hit)) return;
        Cursor = hit == TileStrip.Empty ? Cursors.Default : Cursors.Hand;
        RefreshTime();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        HoverTask(new(-1,-1));
        Cursor = Cursors.Default;
        if (tiles.Hover(TileStrip.Empty)) RefreshTime();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (Leaving) return;
        taskDown = TaskAt(e.Location);
        if (taskDown != null) { pressed = null; return; }
        pressed = e.Button == MouseButtons.Left ? tiles.Hit(e.Location) : null;
        if (pressed is not null and not TileStrip.Empty) { tiles.Pressed = pressed; RefreshTime(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var down = taskDown;
        taskDown = null;
        if (!Leaving && TaskAt(e.Location) is { } hitTask)
        {
            tiles.Pressed = null;
            if (down?.Panel.Id == hitTask.Panel.Id && down.Turn == hitTask.Turn &&
                down.Windows.FirstOrDefault()?.Handle == hitTask.Windows.FirstOrDefault()?.Handle)
                ClickTask(hitTask,e);
            return;
        }
        if (!settings.Dashboard || Leaving) return;
        if (tiles.Pressed != null) { tiles.Pressed = null; RefreshTime(); }
        int hit = tiles.Hit(e.Location);
        if (e.Button == MouseButtons.Right)
            MenuRequested?.Invoke(e.Location, hit);
        else if (e.Button == MouseButtons.Left && pressed == hit && ClientRectangle.Contains(e.Location))
        {
            if (hit is TileStrip.Previous or TileStrip.Next)
            {
                tiles.Turn(hit == TileStrip.Next ? 1 : -1);
                ArrangeTiles();
                RefreshTime();
            }
            else TileClick?.Invoke(hit);
        }
        pressed = null;
    }
}

sealed partial class ClockApplicationContext
{
    [DllImport("user32.dll")]
    static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(nint hwnd);

    internal readonly ContextMenuStrip DashboardMenu = new();
    readonly Action<string> launchTarget;
    nint previousWindow;

    void ToggleSummon()
    {
        if (clock.Summoned) { Dismiss(true); return; }
        if (!settings.Dashboard || Application.OpenForms.Cast<Form>().Any(f => f.Modal)) return;
        var display = ResolveDisplay(settings);
        if (display == null) { Warn("Select an available, unused display in Settings."); return; }
        previousWindow = GetForegroundWindow();
        clock.Apply(settings, display, true);
        sources.Configure(settings.Widgets);
        SetForegroundWindow(clock.Handle);
        clock.Activate();
    }

    void HideOrDismiss()
    {
        if (clock.Summoned) Dismiss(true);
        else Change(s => s.Enabled = false);
    }

    void Dismiss(bool restore)
    {
        if (restore && clock.Summoned) clock.FadeAway(() => FinishDismiss(true));
        else FinishDismiss(restore);
    }

    void FinishDismiss(bool restore)
    {
        if (!clock.Summoned) return;
        DashboardMenu.Close();
        bool returnFocus = restore && GetForegroundWindow() == clock.Handle
            && previousWindow != clock.Handle && IsWindowVisible(previousWindow);
        if (returnFocus) SetForegroundWindow(previousWindow);
        previousWindow = 0;
        clock.Apply(settings, ResolveDisplay(settings));
        sources.Configure(clock.Visible || dialog != null || managing ? settings.Widgets : null);
    }

    void ShowDashboardMenu(Point point, int tile)
    {
        BuildMenu(DashboardMenu, tile);
        DashboardMenu.Show(clock, point);
    }

    void TileClick(int hit)
    {
        if (hit == TileStrip.Empty) Dismiss(true);
        else if (hit == TileStrip.Add) Post(() => { Dismiss(false); EditShortcut(-1); });
        else if (hit >= 0) Launch(settings.Shortcuts[hit]);
    }

    static void OpenTarget(string target)
    {
        using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }

    void Launch(ShortcutTile tile)
    {
        clock.FadeAway(() => FinishDismiss(false));
        try
        {
            if (!ShortcutTile.Valid(tile.Target)) throw new ArgumentException("Invalid shortcut target.");
            launchTarget(tile.Target);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException
            or ArgumentException or IOException or UnauthorizedAccessException)
        {
            Warn($"Could not open {tile.Name}. Right-click the tile to edit it. " + ex.Message);
        }
    }

    void RemoveShortcut(ShortcutTile tile)
    {
        if (MessageBox.Show(dialog, $"Remove “{tile.Name}” from the dashboard? The target will stay in place.",
            "Remove shortcut", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            Change(s => { s.Shortcuts.RemoveAll(t => t.Id == tile.Id); s.Placements.Remove(tile.Key); });
    }
}
