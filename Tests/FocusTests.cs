using System.Runtime.InteropServices;
using DesktopClock;

static partial class Tests
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern nint GetActiveWindow();
    [DllImport("user32.dll")] static extern nint GetFocus();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    static string FocusState()
    {
        var fg = GetForegroundWindow();
        GetWindowThreadProcessId(fg, out var pid);
        return $"fg={fg} ours={pid == Environment.ProcessId} active={GetActiveWindow()} focus={GetFocus()}";
    }

    static void TestFocus()
    {
        using var context = new ClockApplicationContext(new() { Enabled = false }, _ => {});
        var menu = context.TrayMenu;
        for (int i = 0; i < 6; i++)
        {
            menu.Show(Cursor.Position);
            Application.DoEvents();
            menu.Items.Cast<ToolStripItem>().Single(item => item.Text == "Settings…").PerformClick();
            Application.DoEvents();
            var form = Application.OpenForms.Cast<Form>().Single(f => f.Text == "Desktop Clock settings");
            CheckSettingsFocus(form, "Tray opening " + i);
            form.WindowState = FormWindowState.Minimized;
            context.RequestSettings();
            Application.DoEvents();
            CheckSettingsFocus(form, "Restore " + i);
            form.Close();
        }

        // Recreate the previous foreground window taking activation back as the menu closes.
        using var prior = new Form { Text = "Focus test", Size = new(200, 80) };
        prior.Show();
        prior.Activate();
        Application.DoEvents();
        Check(GetForegroundWindow() == prior.Handle, "Focus test needs an interactive desktop. " + FocusState());
        context.RequestSettings();
        bool interrupted = false;
        prior.BeginInvoke(() =>
        {
            prior.Activate();
            interrupted = GetForegroundWindow() == prior.Handle;
        });
        Application.DoEvents();
        Check(interrupted, "Simulated focus handoff");
        var settings = Application.OpenForms.Cast<Form>().Single(f => f.Text == "Desktop Clock settings");
        CheckSettingsFocus(settings, "Recover after menu focus handoff");
        using var next = new Form { Text = "New focus target", Size = new(200, 80) };
        prior.Activate();
        Application.DoEvents();
        context.RequestSettings();
        prior.BeginInvoke(() => { next.Show(); next.Activate(); });
        Application.DoEvents();
        Check(GetForegroundWindow() == next.Handle, "A new foreground window keeps focus");
        settings.Close();
        Console.WriteLine("Passed Settings focus checks");
    }

    static void CheckSettingsFocus(Form form, string scenario)
    {
        for (int i = 0; i < 25; i++)
        {
            Thread.Sleep(10);
            Application.DoEvents();
        }
        Check(IsWindowVisible(form.Handle) && form.WindowState != FormWindowState.Minimized &&
            GetForegroundWindow() == form.Handle && Form.ActiveForm == form && form.ContainsFocus,
            $"{scenario}: visible={IsWindowVisible(form.Handle)} settings={form.Handle} {FocusState()}");
    }
}
