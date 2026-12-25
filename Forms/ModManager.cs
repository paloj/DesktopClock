namespace DesktopClock;

sealed partial class ClockApplicationContext
{
    bool managing;

    void OpenMods(Form? owner)
    {
        if (managing) return;
        using var form = new Form { Icon = tray.Icon, TopMost = settings.TopMost };
        Studio.Dialog(form, "Mod manager", 860, 528);
        Studio.Label(form, "Mod manager", 20, 17, 290, 32, true);
        Studio.Label(form, "Static labels and live data from local files", 20, 50, 460);
        var list = new ListView { Bounds = new(20, 86, 820, 260), View = View.Details,
            FullRowSelect = true, MultiSelect = false, HideSelection = false, BorderStyle = BorderStyle.FixedSingle,
            HeaderStyle = ColumnHeaderStyle.Nonclickable, ShowItemToolTips = true };
        foreach (var column in new[] { ("Widget", 187), ("Source", 87), ("Status", 125), ("Last read", 100), ("Displayed text", 295) })
            list.Columns.Add(column.Item1, column.Item2);
        form.Controls.Add(list);
        var detail = Studio.Label(form, "", 20, 358, 815, 51);
        Widget? Selected() => list.SelectedItems.Count == 0 ? null : list.SelectedItems[0].Tag as Widget;
        void Details()
        {
            var w = Selected();
            detail.ForeColor = w?.Error == null ? Studio.Muted : Color.Firebrick;
            detail.Text = w == null ? "Add a widget to display your own text or connect a local TXT, JSON or CSV file."
                : (w.Kind == WidgetKind.Static ? "Static text" : w.File) + Environment.NewLine + (w.Error ?? "");
        }
        void UpdateRows()
        {
            foreach (ListViewItem item in list.Items)
            {
                var w = (Widget)item.Tag!;
                item.SubItems[2].Text = !w.Enabled ? "Disabled" : w.Kind == WidgetKind.Static ? "Ready"
                    : w.Error != null ? "Read error" : w.Updated == null ? "Waiting" : "Watching";
                item.SubItems[3].Text = w.Updated?.ToString("T") ?? "—";
                item.SubItems[4].Text = w.Text.ReplaceLineEndings("  ");
                item.ForeColor = !w.Enabled ? Color.Gray : w.Error == null ? Studio.Ink : Color.Firebrick;
                item.ToolTipText = w.Error ?? w.File;
            }
            Details();
        }
        void Populate(Guid? selection)
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var w in settings.Widgets)
            {
                var item = new ListViewItem(new[] { w.Name, WidgetData.Format(w).ToString(), "", "", "" }) { Tag = w };
                list.Items.Add(item);
                if (w.Id == selection) item.Selected = true;
            }
            if (list.SelectedItems.Count == 0 && list.Items.Count != 0) list.Items[0].Selected = true;
            list.EndUpdate();
            if (list.SelectedItems.Count > 0) list.SelectedItems[0].EnsureVisible();
            UpdateRows();
        }
        void Store(Widget w)
        {
            Change(s =>
            {
                var copy = s.Widgets.ToList();
                int index = copy.FindIndex(old => old.Id == w.Id);
                if (index < 0) copy.Add(w); else copy[index] = w;
                s.Widgets = copy;
            });
            Populate(w.Id);
        }
        void Edit(Widget? w)
        {
            if (w == null) return;
            using var editor = new WidgetEditor(w, settings);
            if (editor.ShowDialog(form) == DialogResult.OK) Store(editor.Draft);
        }
        Studio.Button(form, "+ Static text", 554, 23, 130, () => Edit(new Widget()));
        Studio.Button(form, "+ File widget", 694, 23, 146, () => Edit(new Widget
            { Kind = WidgetKind.Auto, Template = "{value}", Row = 0 }), true);
        Studio.Button(form, "Edit", 20, 410, 88, () => Edit(Selected()));
        Studio.Button(form, "Duplicate", 118, 410, 105, () =>
        {
            if (Selected() is { } w) Store(w with { Id = Guid.NewGuid(), Name = w.Name + " copy" });
        });
        var toggle = Studio.Button(form, "Disable", 233, 410, 98, () =>
        {
            if (Selected() is { } w) Store(w with { Enabled = !w.Enabled });
        });
        Studio.Button(form, "Remove", 341, 410, 96, () =>
        {
            if (Selected() is not { } w || MessageBox.Show(form, $"Remove “{w.Name}” from the clock? The source file stays on disk.",
                "Remove widget", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Change(s =>
            {
                s.Widgets = s.Widgets.Where(other => other.Id != w.Id).ToList();
                s.Placements.Remove(w.Key);
            });
            Populate(null);
        });
        Studio.Button(form, "Reload files", 710, 410, 130, () => sources.Configure(settings.Widgets, true));
        Studio.Button(form, "Layout editor…", 20, 474, 155, () =>
        {
            var id = Selected()?.Id;
            OpenPlacement(form);
            Populate(id);
        }, true);
        Studio.Label(form, "Manager changes save automatically.", 190, 482, 350);
        ClockHelp.Attach(form, "Mod manager", 634, 474);
        form.CancelButton = Studio.Button(form, "Done", 730, 474, 110, form.Close);
        list.DoubleClick += (_, _) => Edit(Selected());
        list.SelectedIndexChanged += (_, _) =>
        {
            toggle.Text = Selected()?.Enabled == false ? "Enable" : "Disable";
            Details();
        };
        form.Shown += (_, _) => Populate(null);
        managing = true;
        DataChanged += UpdateRows;
        sources.Configure(settings.Widgets);
        try { form.ShowDialog(owner); }
        finally
        {
            managing = false;
            DataChanged -= UpdateRows;
            if (!clock.Visible && dialog == null) sources.Configure(null);
        }
    }
}
