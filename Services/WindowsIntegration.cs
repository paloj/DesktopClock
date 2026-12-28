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

    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    void SetStartup(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            string id = instanceId ?? ClockInstances.Default;
            string name = ClockInstances.StartupName(id);
            string command = $"\"{Application.ExecutablePath}\"" +
                (id == ClockInstances.Default ? "" : $" --instance {id}");
            if (enabled) key.SetValue(name, command);
            else key.DeleteValue(name, false);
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
        if (!clock.SetHotkey(enabled ? settings.VisibilityKey : Keys.None))
        {
            Warn($"{DashboardKey.Label(settings.VisibilityKey)} is unavailable. Choose another visibility hotkey.");
            UpdateSettings();
            return;
        }
        Change(s => s.Hotkey = enabled);
    }

    void ChooseVisibilityKey()
    {
        using var form = new Form { Icon = tray.Icon };
        Studio.Dialog(form, "Visibility hotkey", 440, 190);
        Studio.Label(form, "Choose a shortcut for this clock.", 20, 16, 400);
        Keys[] choices = [Keys.Control | Keys.Alt, Keys.Control | Keys.Shift, Keys.Alt | Keys.Shift,
            Keys.Control | Keys.Alt | Keys.Shift, Keys.Control, Keys.Alt];
        var mods = new ComboBox { Bounds = new(20, 55, 230, 26), DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var m in choices) mods.Items.Add(DashboardKey.Label(m | Keys.K)[..^2]);
        mods.SelectedIndex = Array.IndexOf(choices, settings.VisibilityKey & Keys.Modifiers);
        var key = new ComboBox { Bounds = new(260, 55, 150, 26), DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (Keys k in Enum.GetValues<Keys>().Distinct().Where(k => (k & Keys.Modifiers) == 0 && DashboardKey.Valid(Keys.Control | k)))
            key.Items.Add(k);
        key.SelectedItem = settings.VisibilityKey & Keys.KeyCode;
        form.Controls.AddRange([mods, key]);
        form.CancelButton = Studio.Button(form, "Cancel", 196, 132, 100, form.Close);
        form.AcceptButton = Studio.Button(form, "Apply", 310, 132, 100, () =>
        {
            if (mods.SelectedIndex < 0 || key.SelectedItem is not Keys selected) return;
            var binding = choices[mods.SelectedIndex] | selected;
            if (!DashboardKey.Valid(binding) || (settings.Hotkey && !settings.Dashboard && !clock.SetHotkey(binding)))
            {
                MessageBox.Show(form, "This combination is reserved or already in use. Choose another hotkey.",
                    "Hotkey unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Change(s => s.VisibilityKey = binding);
            form.Close();
        }, true);
        form.ShowDialog(dialog);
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
        else if (m.Msg == 0x0021 && (DesktopMode || TaskAt(PointToClient(Cursor.Position)) != null)) m.Result = 3; // MA_NOACTIVATE, still deliver the click
        else base.WndProc(ref m);
    }
}
