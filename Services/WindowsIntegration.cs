using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace DesktopClock;

sealed partial class ClockApplicationContext
{
    [StructLayout(LayoutKind.Sequential)]
    struct LastInputInfo
    {
        public uint Size, Time;
    }

    [DllImport("user32.dll")]
    static extern bool GetLastInputInfo(ref LastInputInfo info);

    static uint? LastInputTime()
    {
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        return GetLastInputInfo(ref info) ? info.Time : null;
    }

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
    Keys registered;
    int hotkeyId;

    public bool SetHotkey(bool enabled) => SetHotkey(enabled ? DashboardKey.Default : Keys.None);

    public bool SetHotkey(Keys keys)
    {
        if (registered == keys) return true;
        // Reserve the replacement before releasing the working binding.
        int next = hotkeyId == 1 ? 2 : 1;
        if (keys != Keys.None)
        {
            uint mods = 0x4000u | (keys.HasFlag(Keys.Alt) ? 1u : 0u)
                | (keys.HasFlag(Keys.Control) ? 2u : 0u) | (keys.HasFlag(Keys.Shift) ? 4u : 0u);
            if (!DashboardKey.Valid(keys) || !RegisterHotKey(Handle, next, mods, (uint)(keys & Keys.KeyCode)))
                return false;
        }
        if (registered != Keys.None) UnregisterHotKey(Handle, hotkeyId);
        hotkeyId = next;
        registered = keys;
        return true;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && registered != Keys.None && m.WParam == hotkeyId) HotkeyPressed?.Invoke();
        else if (m.Msg == 0x0021 && DesktopMode) m.Result = 3; // MA_NOACTIVATE, still deliver the click
        else base.WndProc(ref m);
    }
}
