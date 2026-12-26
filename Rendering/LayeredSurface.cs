using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace DesktopClock;

// One top-down premultiplied BGRA buffer shared by GDI+ and the Windows compositor.
sealed class LayeredSurface : IDisposable
{
    const int ExStyle = -20, Layered = 0x80000;
    const uint AlphaBlend = 2;
    IntPtr dc, dib, original;
    Bitmap? bitmap;
    Graphics? graphics;
    public Size Size { get; }

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo
    {
        public uint HeaderSize;
        public int Width, Height;
        public ushort Planes, Bits;
        public uint Compression, ImageBytes;
        public int XResolution, YResolution;
        public uint PaletteSize, ImportantColors, Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Blend
    {
        public byte Operation, Flags, Opacity, AlphaFormat;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll", SetLastError = true)]
    static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr pixels, IntPtr section, uint offset);
    [DllImport("gdi32.dll", SetLastError = true)]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern nint GetStyle(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    static extern nint SetStyle(IntPtr hwnd, int index, nint style);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr destination, IntPtr position, ref Size size,
        IntPtr source, ref Point origin, uint colorKey, ref Blend blend, uint flags);

    public static bool IsLayered(IntPtr window) => (GetStyle(window, ExStyle) & Layered) != 0;

    public static void Enable(IntPtr window, bool enabled)
    {
        nint style = GetStyle(window, ExStyle);
        if (((style & Layered) != 0) == enabled) return;
        SetStyle(window, ExStyle, enabled ? style | Layered : style & ~Layered);
        if (IsLayered(window) != enabled) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public LayeredSurface(Size size)
    {
        Size = size;
        try
        {
            dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) throw new Win32Exception();
            var info = new BitmapInfo { HeaderSize = 40, Width = size.Width, Height = -size.Height, Planes = 1, Bits = 32 };
            dib = CreateDIBSection(dc, ref info, 0, out var pixels, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) throw new Win32Exception();
            original = SelectObject(dc, dib);
            if (original == IntPtr.Zero) throw new Win32Exception();
            bitmap = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, pixels);
            graphics = Graphics.FromImage(bitmap);
        }
        catch { Dispose(); throw; }
    }

    public void Present(IntPtr window, ClockRenderer renderer, ClockSettings settings, TileStrip tiles, TileFrame frame)
    {
        var options = frame.Motion == null ? settings : settings with
        {
            BackgroundOpacity = Math.Max(1, (int)Math.Round(settings.BackgroundOpacity * frame.Background))
        };
        renderer.Draw(graphics!, Size, options, DateTime.Now);
        tiles.Draw(graphics!, renderer, frame: frame);
        graphics!.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        var origin = Point.Empty;
        var size = Size;
        var blend = new Blend { Opacity = 255, AlphaFormat = 1 };
        if (!UpdateLayeredWindow(window, IntPtr.Zero, IntPtr.Zero, ref size, dc, ref origin, 0, ref blend, AlphaBlend))
            throw new Win32Exception();
    }

    public void Dispose()
    {
        graphics?.Dispose();
        bitmap?.Dispose();
        graphics = null;
        bitmap = null;
        if (original != IntPtr.Zero) SelectObject(dc, original);
        if (dib != IntPtr.Zero) DeleteObject(dib);
        if (dc != IntPtr.Zero) DeleteDC(dc);
        dc = dib = original = IntPtr.Zero;
    }
}
