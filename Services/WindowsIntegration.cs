using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace DesktopClock;

sealed partial class ClockApplicationContext
{
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr hwnd, int command);

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    void SetStartup(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) key.SetValue("DesktopClock", $"\"{Application.ExecutablePath}\"");
            else key.DeleteValue("DesktopClock", false);
            Change(s => s.Startup = enabled);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Warn("Could not change startup. " + e.Message);
            UpdateSettings();
        }
    }

    void SetHotkey(bool enabled)
    {
        if (!clock.SetHotkey(enabled))
        {
            Warn("Ctrl+Alt+K is unavailable. Another application may be using it.");
            enabled = false;
        }
        Change(s => s.Hotkey = enabled);
    }
}

sealed partial class ClockForm
{
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    void Position(Rectangle target)
    {
        // Bypass WinForms' maximum tracking size without taking focus or changing Z order.
        if (Bounds != target && !SetWindowPos(Handle, IntPtr.Zero, target.X, target.Y,
                target.Width, target.Height, 0x0400 | 0x0010 | 0x0004))
            Bounds = target;
    }

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    public event Action? HotkeyPressed;
    bool registered;

    public bool SetHotkey(bool enabled)
    {
        if (registered == enabled) return true;
        if (enabled) registered = RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.K);
        else { UnregisterHotKey(Handle, 1); registered = false; }
        return registered == enabled;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam == 1) HotkeyPressed?.Invoke();
        else base.WndProc(ref m);
    }
}
