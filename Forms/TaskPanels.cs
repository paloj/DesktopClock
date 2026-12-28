namespace DesktopClock;

sealed partial class ClockForm
{
    TaskTracker? tracker;
    TaskView.Hit? taskDown;
    ToolTip? taskTip;
    ContextMenuStrip? taskMenu;
    internal event Action? TaskActivated;
    internal TaskView? Tasks => renderer.Tasks;

    void DisposeTasks()
    {
        tracker?.Dispose(); tracker = null;
        taskTip?.Dispose(); taskTip = null;
        taskMenu?.Dispose(); taskMenu = null;
        renderer.Tasks = null;
        taskDown = null;
    }

    void ConfigureTasks(DisplayInfo? display)
    {
        taskDown = null;
        if (!settings.Enabled || display == null || !settings.TaskPanels.Any(p => p.Enabled))
        {
            DisposeTasks();
            return;
        }
        var view = renderer.Tasks ??= new();
        view.Screen = TaskTracker.Number(Screen.FromRectangle(display.Bounds));
        view.Hits.Clear();
        foreach (var id in view.Pages.Keys.Where(id=>settings.TaskPanels.All(p=>p.Id!=id)).ToList())
            view.Pages.Remove(id);
        if (tracker != null) return;
        tracker = new TaskTracker(items =>
        {
            if (view.Windows.SequenceEqual(items)) return;
            view.Windows = items;
            if (Visible && !IsDisposed) RefreshTime();
        });
        tracker.Refresh();
    }

    TaskView.Hit? TaskAt(Point p) => tracker != null && tiles.Hit(p) == TileStrip.Empty ? Tasks?.At(p) : null;

    bool HoverTask(Point point)
    {
        if (tracker == null || Tasks is not { } view) return false;
        var hit = TaskAt(point);
        var previous = view.At(view.Hover);
        view.Hover = hit == null ? new(-1,-1) : point;
        if (previous != hit)
        {
            taskTip ??= new ToolTip { ShowAlways = true };
            taskTip.SetToolTip(this,hit == null ? "" : string.Join(Environment.NewLine,hit.Windows.Select(w=>w.Title)));
            Cursor = hit == null ? Cursors.Default : Cursors.Hand;
            tiles.Hover(TileStrip.Empty);
            RefreshTime();
        }
        return hit != null;
    }

    void ClickTask(TaskView.Hit hit, MouseEventArgs e)
    {
        if (Tasks is not { } view) return;
        var p = hit.Panel;
        if (hit.Turn != 0 && e.Button == MouseButtons.Left)
        {
            view.Pages[p.Id] += hit.Turn;
            RefreshTime();
            return;
        }
        void Activate(TaskWindow w)
        {
            TaskActivated?.Invoke();
            TaskTracker.Command(w,9);
        }
        if (hit.Windows.Length == 1 && e.Button != MouseButtons.Right)
        {
            var w = hit.Windows[0];
            if (e.Button == MouseButtons.Middle && p.MiddleClickClose) TaskTracker.Command(w,0);
            if (e.Button == MouseButtons.Left)
            {
                if (w.Active && p.ClickActiveToMinimize) TaskTracker.Command(w,6);
                else Activate(w);
            }
            return;
        }
        if (e.Button == MouseButtons.Middle || hit.Windows.Length == 0) return;
        taskMenu?.Dispose();
        taskMenu = new ContextMenuStrip();
        foreach (var w in hit.Windows)
        {
            var entry = new ToolStripMenuItem(w.Title.Replace("&","&&"));
            taskMenu.Items.Add(entry);
            if (e.Button == MouseButtons.Left) entry.Click += (_,_) => Activate(w);
            else
            {
                var actions = hit.Windows.Length == 1 ? taskMenu.Items : entry.DropDownItems;
                if (hit.Windows.Length == 1) entry.Enabled = false;
                actions.Add("Activate / restore",null,(_,_) => Activate(w));
                actions.Add("Minimize",null,(_,_) => TaskTracker.Command(w,6));
                actions.Add("Close window",null,(_,_) => TaskTracker.Command(w,0));
            }
        }
        taskMenu.Show(this,e.Location);
    }
}

sealed partial class ClockApplicationContext
{
    void OpenTasks(Form? owner)
    {
        using var form = new Form { Text = "Task panels", ClientSize = new(740,570), StartPosition = FormStartPosition.CenterParent,
            AutoScaleDimensions = new(96,96), AutoScaleMode = AutoScaleMode.Dpi, MinimumSize = new(680,520) };
        var panels = settings.TaskPanels.Select(p => p with {}).ToList();
        var list = new ListBox { Bounds = new(16,54,216,360), IntegralHeight = false, Anchor = AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom };
        var grid = new PropertyGrid { Bounds = new(246,16,478,490), ToolbarVisible = false,
            Anchor = AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom };
        var info = new Label { Bounds = new(16,426,220,130), Anchor = AnchorStyles.Bottom|AnchorStyles.Left,
            Text = "Move and resize in Layout Editor.\n\nColors use #RRGGBB. Filters use comma-separated process names.\n\nDisplays: " +
                string.Join(", ",Screen.AllScreens.Select(TaskTracker.Number)) };
        form.Controls.AddRange([list,grid,info]);
        void Reload(int index)
        {
            list.Items.Clear();
            foreach (var p in panels) list.Items.Add((p.Enabled ? "" : "[off] ") + p.Title);
            list.SelectedIndex = Math.Min(index,panels.Count-1);
        }
        list.SelectedIndexChanged += (_,_) => grid.SelectedObject = list.SelectedIndex < 0 ? null : panels[list.SelectedIndex];
        grid.PropertyValueChanged += (_,_) =>
        {
            if (grid.SelectedObject is not TaskPanel p) return;
            p.Normalize();
            list.Items[list.SelectedIndex] = (p.Enabled ? "" : "[off] ") + p.Title;
            grid.Refresh();
        };
        Studio.Button(form,"+ Add",16,12,100,()=>{ panels.Add(new()); Reload(panels.Count-1); });
        Studio.Button(form,"Remove",122,12,110,()=>{
            int index = list.SelectedIndex;
            if (index >= 0) { panels.RemoveAt(index); Reload(index); }
        });
        ClockHelp.Attach(form,"Task panels",246,520);
        form.Controls.OfType<Button>().Last(b=>b.Text.Contains("Help")).Anchor = AnchorStyles.Left|AnchorStyles.Bottom;
        var cancel = Studio.Button(form,"Cancel",504,520,104,()=>form.DialogResult = DialogResult.Cancel);
        var save = Studio.Button(form,"Save",620,520,104,()=>form.DialogResult = DialogResult.OK,true);
        cancel.Anchor = save.Anchor = AnchorStyles.Right|AnchorStyles.Bottom;
        form.CancelButton = cancel;
        Reload(0);
        if (form.ShowDialog(owner) != DialogResult.OK) return;
        Change(s=>{
            foreach (var old in s.TaskPanels.Where(old => panels.All(p=>p.Id != old.Id))) s.Placements.Remove(old.Key);
            s.TaskPanels = panels;
        });
    }
}
