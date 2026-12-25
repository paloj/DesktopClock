namespace DesktopClock;

// Watcher events, scheduling and publishing results are serialized on the UI thread.
sealed class WidgetSources(Control owner, Action<bool> updated) : IDisposable
{
    readonly Dictionary<string, FileSystemWatcher> watchers = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Widget>> files = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, long> pending = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> busy = new(StringComparer.OrdinalIgnoreCase);
    readonly System.Windows.Forms.Timer timer = new();
    List<Widget>? configured;
    bool disposed;

    public void Configure(List<Widget>? widgets, bool force = false)
    {
        if (!force && ReferenceEquals(configured, widgets)) return;
        configured = widgets;
        timer.Stop();
        timer.Tick -= Tick;
        foreach (var watcher in watchers.Values) watcher.Dispose();
        watchers.Clear();
        files.Clear();
        pending.Clear();
        if (widgets == null) return;
        timer.Tick += Tick;
        foreach (var w in widgets.Where(w => w.Enabled && w.Kind != WidgetKind.Static))
        {
            try
            {
                string path = WidgetData.FullPath(w.File);
                if (!files.TryGetValue(path, out var group)) files[path] = group = [];
                group.Add(w);
            }
            catch (Exception e) { w.Error = e.Message; }
        }
        foreach (var path in files.Keys)
        {
            Watch(path);
            Queue(path, 1);
        }
    }

    void Watch(string path)
    {
        string directory = Path.GetDirectoryName(path)!;
        if (watchers.ContainsKey(directory)) return;
        try
        {
            var watcher = new FileSystemWatcher(directory)
            {
                SynchronizingObject = owner,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
            };
            foreach (var file in files.Keys)
                if (StringComparer.OrdinalIgnoreCase.Equals(Path.GetDirectoryName(file), directory))
                    watcher.Filters.Add(Path.GetFileName(file));
            watchers.Add(directory, watcher);
            watcher.Created += Changed;
            watcher.Changed += Changed;
            watcher.Deleted += Changed;
            watcher.Renamed += (_, e) => { Queue(e.OldFullPath); Queue(e.FullPath); };
            watcher.Error += (_, _) =>
            {
                if (disposed || watchers.GetValueOrDefault(directory) != watcher || !watchers.Remove(directory, out var failed)) return;
                failed.Dispose();
                foreach (var file in files.Keys) Queue(file);
            };
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            if (watchers.Remove(directory, out var failed)) failed.Dispose();
        }
    }

    void Changed(object sender, FileSystemEventArgs e) => Queue(e.FullPath);

    void Queue(string path, int delay = 100)
    {
        if (disposed || !files.ContainsKey(path)) return;
        long now = Environment.TickCount64;
        if (pending.TryGetValue(path, out long due) && due <= now + delay) return;
        pending[path] = now + delay;
        Schedule();
    }

    void Schedule()
    {
        if (disposed) return;
        timer.Stop();
        long next = pending.Where(p => !busy.Contains(p.Key)).Select(p => p.Value).DefaultIfEmpty(long.MaxValue).Min();
        if (next == long.MaxValue) return;
        timer.Interval = (int)Math.Clamp(next - Environment.TickCount64, 1, 10000);
        timer.Start();
    }

    void Tick(object? sender, EventArgs e)
    {
        timer.Stop();
        foreach (var path in pending.Keys.ToArray())
        {
            if (pending[path] > Environment.TickCount64 || !busy.Add(path)) continue;
            pending.Remove(path);
            Watch(path);
            _ = Load(path, files[path]);
        }
        Schedule();
    }

    async Task Load(string path, List<Widget> group)
    {
        try
        {
            List<WidgetData.Result> results = [];
            for (int attempt = 0; attempt < 4; attempt++)
            {
                results = await Task.Run(() =>
                {
                    try { return WidgetData.Parse(WidgetData.Read(path), group); }
                    catch (Exception e) { return group.Select(w => new WidgetData.Result(w, null, e.Message)).ToList(); }
                });
                if (disposed || files.GetValueOrDefault(path) != group) return;
                if (results.All(r => r.Error == null) || attempt == 3) break;
                await Task.Delay(250);
                if (disposed || files.GetValueOrDefault(path) != group) return;
            }
            bool redraw = false;
            foreach (var result in results)
            {
                var w = result.Widget;
                string old = w.Text;
                w.Error = result.Error;
                if (result.Value != null)
                {
                    w.LastGood = result.Value;
                    w.Updated = DateTime.Now;
                }
                redraw |= old != w.Text;
            }
            updated(redraw);
            if (!watchers.ContainsKey(Path.GetDirectoryName(path)!)) Queue(path, 5000);
        }
        finally
        {
            busy.Remove(path);
            Schedule();
        }
    }

    public void Dispose()
    {
        disposed = true;
        Configure(null, true);
        timer.Dispose();
    }
}
