using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopClock;

sealed record TaskWindow(nint Handle, int Pid, string App, string Title, string Screen,
    bool Current, bool Minimized, bool Active, Bitmap? Icon = null);

sealed class TaskTracker : IDisposable
{
    const string User = "user32.dll";
    delegate void WinEvent(nint hook, uint type, nint hwnd, int obj, int child, uint thread, uint time);
    [DllImport(User)] static extern nint SetWinEventHook(uint first,uint last,nint mod,WinEvent callback,uint pid,uint thread,uint flags);
    [DllImport(User)] static extern bool UnhookWinEvent(nint hook);
    delegate bool Visit(nint hwnd,nint data);
    [DllImport(User)] static extern bool EnumWindows(Visit callback,nint data);
    [DllImport(User)] static extern bool IsWindowVisible(nint h);
    [DllImport(User)] static extern bool IsIconic(nint h);
    [DllImport(User)] static extern nint GetForegroundWindow();
    [DllImport(User)] static extern nint GetWindow(nint h,int cmd);
    [DllImport(User)] static extern int GetWindowLongW(nint h,int index);
    [DllImport(User)] static extern uint GetWindowThreadProcessId(nint h,out int pid);
    [DllImport(User,CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder text,int length);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int attr,out int value,int size);
    [DllImport(User)] static extern bool ShowWindowAsync(nint h,int cmd);
    [DllImport(User)] static extern bool SetForegroundWindow(nint h);
    [DllImport(User)] static extern bool PostMessageW(nint h,int msg,nint w,nint l);
    [DllImport(User)] static extern nint SendMessageTimeoutW(nint h,int msg,nint w,nint l,uint flags,uint timeout,out nint result);
    [DllImport(User)] static extern nint GetClassLongPtrW(nint h,int index);

    [ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopManager { [PreserveSig] int IsWindowOnCurrentVirtualDesktop(nint h, out int current); }
    readonly IDesktopManager? desktops;
    readonly WinEvent callback;
    readonly List<nint> hooks = [];
    readonly System.Windows.Forms.Timer debounce = new() { Interval = 140 };
    readonly Dictionary<(nint,int), Bitmap> icons = [];
    readonly List<(nint,int)> recent = [];
    readonly Action<List<TaskWindow>> changed;
    bool disposed;
    internal TaskTracker(Action<List<TaskWindow>> changed)
    {
        this.changed = changed;
        try { desktops = (IDesktopManager?)Activator.CreateInstance(Type.GetTypeFromCLSID(new("AA509086-5CA9-4C25-8F95-589D3C07B48A"))!); }
        catch (COMException) { }
        callback = (_,_,h,obj,child,_,_) => {
            if (!disposed && h != 0 && obj == 0 && child == 0 && !debounce.Enabled) debounce.Start();
        };
        debounce.Tick += (_,_) => { debounce.Stop(); Refresh(); };
        // Foreground, move and minimize completion, show/hide, title and cloak changes.
        foreach (var (first,last) in new (uint,uint)[] { (3,3),(11,11),(22,23),(0x8001,0x8003),(0x800C,0x800C),(0x8017,0x8018) })
        {
            var hook = SetWinEventHook(first,last,0,callback,0,0,2);
            if (hook != 0) hooks.Add(hook);
        }
    }

    internal static string Number(Screen screen) => new(screen.DeviceName.Where(char.IsDigit).ToArray());
    internal static void Command(TaskWindow w, int cmd)
    {
        GetWindowThreadProcessId(w.Handle,out int pid);
        if (pid != w.Pid || pid == Environment.ProcessId) return;
        if (cmd == 0) PostMessageW(w.Handle,0x10,0,0);
        else if (cmd == 6) ShowWindowAsync(w.Handle,6);
        else
        {
            if (IsIconic(w.Handle)) ShowWindowAsync(w.Handle,9);
            SetForegroundWindow(w.Handle);
        }
    }

    internal void Refresh()
    {
        if (disposed) return;
        var list = new List<TaskWindow>();
        var foreground = GetForegroundWindow();
        var alive = new HashSet<(nint,int)>();
        EnumWindows((h,_) => {
            try { return VisitWindow(h); }
            // A foreign HWND, icon or shell connection may disappear mid-enumeration.
            catch (Exception e) when (e is ExternalException or InvalidOperationException or ArgumentException) { return true; }
        },0);
        bool VisitWindow(nint h)
        {
            if (!IsWindowVisible(h)) return true;
            GetWindowThreadProcessId(h,out int pid);
            if (pid == Environment.ProcessId || pid == 0) return true;
            int ex = GetWindowLongW(h,-20);
            if ((ex & 0x40000) == 0 && ((ex & 0x8000080) != 0 || GetWindow(h,4) != 0)) return true;
            var text = new StringBuilder(1024);
            if (GetWindowText(h,text,text.Capacity) == 0 || text.ToString() == "Program Manager") return true;
            DwmGetWindowAttribute(h,14,out int cloak,4);
            bool current = cloak == 0;
            if (desktops != null && desktops.IsWindowOnCurrentVirtualDesktop(h,out int here) == 0) current = here != 0;
            if (cloak != 0 && current) return true;
            string app;
            try { using var process = Process.GetProcessById(pid); app = process.ProcessName; }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return true; }
            if (app.Equals("DesktopClock",StringComparison.OrdinalIgnoreCase)) return true;
            var key = (h,pid);
            alive.Add(key);
            if (!icons.TryGetValue(key,out var icon))
            {
                SendMessageTimeoutW(h,0x7F,1,0,2,20,out var raw);
                if (raw == 0) raw = GetClassLongPtrW(h,-14);
                try { icon = raw == 0 ? SystemIcons.Application.ToBitmap() : Icon.FromHandle(raw).ToBitmap(); }
                catch (Exception e) when (e is ArgumentException or ExternalException) { icon = SystemIcons.Application.ToBitmap(); }
                icons[key] = icon;
            }
            list.Add(new(h,pid,app,text.ToString(),Number(Screen.FromHandle(h)),current,IsIconic(h),h == foreground,icon));
            return true;
        }
        recent.RemoveAll(key => !alive.Contains(key));
        foreach (var w in list)
        {
            var key = (w.Handle,w.Pid);
            if (w.Active) { recent.Remove(key); recent.Insert(0,key); }
            else if (!recent.Contains(key)) recent.Add(key);
        }
        var order = recent.Select((key,index) => (key,index)).ToDictionary(x => x.key,x => x.index);
        changed(list.OrderBy(w => order[(w.Handle,w.Pid)]).ToList());
        foreach (var key in icons.Keys.Where(k => !alive.Contains(k)).ToArray()) { icons[key].Dispose(); icons.Remove(key); }
    }

    public void Dispose()
    {
        disposed = true;
        foreach (var hook in hooks) UnhookWinEvent(hook);
        debounce.Dispose();
        foreach (var icon in icons.Values) icon.Dispose();
        icons.Clear();
        if (desktops != null) Marshal.ReleaseComObject(desktops);
    }
}
