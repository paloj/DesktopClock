namespace DesktopClock;

sealed partial class ClockApplicationContext
{
    void OpenDashboard()
    {
        using var form = new Form { Icon = tray.Icon, TopMost = dialog?.TopMost == true };
        Studio.Dialog(form, "Dashboard settings", 534, 462);
        var appearance = settings.TileAppearance;
        var animation = settings.SummonAnimation;
        Studio.Label(form, "Dashboard", 20, 16, 300, 32, true);
        var enabled = new CheckBox { Text = "Enable Dashboard in Desktop mode", AutoSize = true,
            Location = new(20, 58), Checked = settings.Dashboard };
        Studio.Label(form, "The clock stays behind apps. Summon it above them, then click a tile to launch or click outside the tiles to return.", 20, 86, 493, 44);
        Studio.Label(form, "Summon hotkey", 20, 148, 143);
        var mods = new ComboBox { Bounds = new(168, 144, 210, 26), DropDownStyle = ComboBoxStyle.DropDownList };
        Keys[] choices = [Keys.Control | Keys.Alt, Keys.Control | Keys.Shift, Keys.Alt | Keys.Shift,
            Keys.Control | Keys.Alt | Keys.Shift, Keys.Control, Keys.Alt];
        foreach (var m in choices) mods.Items.Add(DashboardKey.Label(m | Keys.K)[..^2]);
        mods.SelectedIndex = Array.IndexOf(choices, settings.SummonKey & Keys.Modifiers);
        var key = new ComboBox { Bounds = new(390, 144, 120, 26), DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (Keys k in Enum.GetValues<Keys>().Distinct().Where(k => (k & Keys.Modifiers) == 0 && DashboardKey.Valid(Keys.Control | k)))
            key.Items.Add(k);
        key.SelectedItem = settings.SummonKey & Keys.KeyCode;
        Studio.Label(form, "Replaces the clock visibility hotkey while Dashboard is enabled.", 20, 180, 490);
        Studio.Label(form, "Summoned background opacity (%)", 20, 220, 320);
        var opacity = new NumericUpDown { Bounds = new(390, 216, 120, 26), Minimum = 1, Maximum = 100, Value = settings.SummonOpacity };
        var only = new CheckBox { Text = "Only show shortcut tiles when summoned", AutoSize = true,
            Location = new(20, 260), Checked = settings.TilesOnSummonOnly };
        form.Controls.AddRange([enabled, mods, key, opacity, only]);
        Studio.Label(form, "Use the + tile to add a shortcut. Right-click a tile to edit or remove it. Press Esc or the hotkey again to dismiss.", 20, 300, 490, 44);
        Studio.Button(form, "Tile appearance and animations…", 20, 352, 278, () =>
        {
            using var editor = new TileStyleEditor(appearance, animation);
            if (editor.ShowDialog(form) != DialogResult.OK) return;
            appearance = editor.Style;
            animation = editor.Motion;
        });
        ClockHelp.Attach(form, "Dashboard", 20, 408);
        form.CancelButton = Studio.Button(form, "Cancel", 280, 408, 108, form.Close);
        form.AcceptButton = Studio.Button(form, "Apply", 398, 408, 112, () =>
        {
            var binding = choices[mods.SelectedIndex] | (Keys)key.SelectedItem!;
            Keys active = enabled.Checked ? binding : settings.Hotkey ? settings.VisibilityKey : Keys.None;
            if (!DashboardKey.Valid(binding) || !clock.SetHotkey(active))
            {
                if (enabled.Checked || !DashboardKey.Valid(binding))
                {
                    MessageBox.Show(form, "This combination is reserved or already in use. Choose another hotkey.",
                        "Hotkey unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                clock.SetHotkey(false);
                settings.Hotkey = false;
                Warn($"{DashboardKey.Label(settings.VisibilityKey)} is unavailable. Clock visibility hotkey disabled.");
            }
            Change(s =>
            {
                if (enabled.Checked && !s.Dashboard) s.Enabled = true;
                s.Dashboard = enabled.Checked;
                s.TileAppearance = appearance;
                s.SummonAnimation = animation;
                s.SummonKey = binding;
                s.SummonOpacity = (int)opacity.Value;
                s.TilesOnSummonOnly = only.Checked;
            });
            form.Close();
        }, true);
        if (dialog == null) form.StartPosition = FormStartPosition.CenterScreen;
        form.ShowDialog(dialog);
    }

    void EditShortcut(int index)
    {
        var existing = index < 0 ? null : settings.Shortcuts[index];
        using var form = new Form { Icon = tray.Icon };
        Studio.Dialog(form, existing == null ? "Add shortcut" : "Edit shortcut", 570, 417);
        var appearance = existing?.Appearance;
        var iconPath = existing?.IconPath;
        Studio.Label(form, "Shortcut tile", 20, 16, 400, 32, true);
        Studio.Label(form, "Application, Windows shortcut, file, folder or web address", 20, 61, 530);
        var target = new TextBox { Bounds = new(20, 86, 530, 26), Text = existing?.Target ?? "" };
        var name = new TextBox { Bounds = new(20, 198, 530, 26), MaxLength = 100, Text = existing?.Name ?? "" };
        form.Controls.AddRange([target, name]);
        target.TextChanged += (_, _) => name.PlaceholderText = ShortcutTile.SuggestedName(target.Text.Trim().Trim('"'));
        Studio.Button(form, "Browse files…", 20, 120, 144, () =>
        {
            using var browse = new OpenFileDialog { DereferenceLinks = false, RestoreDirectory = true,
                Filter = "All files|*.*|Applications and shortcuts|*.exe;*.lnk;*.url" };
            if (browse.ShowDialog(form) == DialogResult.OK) target.Text = browse.FileName;
        });
        Studio.Button(form, "Browse folders…", 174, 120, 150, () =>
        {
            using var browse = new FolderBrowserDialog();
            if (browse.ShowDialog(form) == DialogResult.OK) target.Text = browse.SelectedPath;
        });
        Studio.Label(form, "Label  ·  leave blank to use the target name", 20, 174, 530);
        var inherit = new CheckBox { Text = "Use global appearance", AutoSize = true, Checked = appearance == null,
            Location = new(20, 252) };
        form.Controls.Add(inherit);
        Studio.Button(form, "Customize appearance…", 320, 244, 230, () =>
        {
            using var editor = new TileStyleEditor(appearance ?? settings.TileAppearance, settings.SummonAnimation, true);
            if (editor.ShowDialog(form) != DialogResult.OK) return;
            appearance = editor.Style;
            inherit.Checked = false;
        });
        var iconName = Studio.Label(form, Path.GetFileName(iconPath) ?? "Automatic icon", 20, 300, 286);
        Studio.Button(form, "Icon…", 320, 292, 108, () =>
        {
            using var browse = new OpenFileDialog { Filter = "Tile images|*.ico;*.png;*.jpg;*.jpeg", RestoreDirectory = true };
            if (browse.ShowDialog(form) != DialogResult.OK) return;
            iconPath = browse.FileName;
            iconName.Text = Path.GetFileName(iconPath);
        });
        Studio.Button(form, "Automatic", 438, 292, 112, () => { iconPath = null; iconName.Text = "Automatic icon"; });
        ClockHelp.Attach(form, "Shortcut tiles", 20, 361);
        form.CancelButton = Studio.Button(form, "Cancel", 320, 361, 108, form.Close);
        form.AcceptButton = Studio.Button(form, existing == null ? "Add tile" : "Save", 438, 361, 112, () =>
        {
            string path = target.Text.Trim().Trim('"');
            if (!ShortcutTile.Valid(path) || !(ShortcutTile.Web(path) || File.Exists(path) || Directory.Exists(path)))
            {
                MessageBox.Show(form, "Choose an existing file or folder, or enter an HTTP or HTTPS address.", "Check target");
                return;
            }
            string label = string.IsNullOrWhiteSpace(name.Text) ? ShortcutTile.SuggestedName(path) : name.Text.Trim();
            var tile = new ShortcutTile(string.IsNullOrWhiteSpace(label) ? path : label, path)
                { Id = existing?.Id ?? Guid.NewGuid(), IconPath = iconPath,
                    Appearance = inherit.Checked ? null : appearance ?? settings.TileAppearance };
            Change(s =>
            {
                if (index < 0) s.Shortcuts.Add(tile);
                else s.Shortcuts[index] = tile;
            });
            form.Close();
        }, true);
        form.StartPosition = FormStartPosition.CenterScreen;
        form.ShowDialog(dialog);
    }
}
