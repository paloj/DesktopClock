using System.Runtime.InteropServices;

namespace DesktopClock;

sealed record DisplayInfo(string Id, string Name, Rectangle Bounds, bool Primary)
{
    public override string ToString() => Name;
}

static class DisplayService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Path;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string device, int index, ref DisplayDevice result, uint flags);

    public static DisplayInfo[] Read()
    {
        var list = new List<DisplayInfo>();
        foreach (var screen in Screen.AllScreens)
        {
            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            // EDD_GET_DEVICE_INTERFACE_NAME returns the monitor interface path.
            for (int i = 0; EnumDisplayDevices(screen.DeviceName, i, ref device, 1); i++)
            {
                if ((device.Flags & 1) == 0 || string.IsNullOrEmpty(device.Path)) continue;
                var b = screen.Bounds;
                string label = $"{screen.DeviceName.Split('\\').Last()} · {device.Description} ({b.Width} × {b.Height})";
                list.Add(new(device.Path, label, b, screen.Primary));
            }
        }
        return list.ToArray();
    }

    public static DisplayInfo? Resolve(DisplayInfo[] screens, ClockSettings settings)
    {
        if (settings.Display == null)
            settings.Display = screens.OrderBy(d => d.Primary).FirstOrDefault()?.Id;
        var matches = screens.Where(d => string.Equals(d.Id, settings.Display,
            StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
