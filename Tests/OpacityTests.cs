using DesktopClock;
using System.Drawing.Imaging;
using System.Text.Json;

static partial class Tests
{
    static void TestOpacity(ClockForm form)
    {
        var s = new ClockSettings { Background = "#804020", Style = ClockStyle.SevenSegment,
            Size = 100, Brightness = 100, Glow = 0, SegmentBackgroundGlow = 0,
            FadeInMs = 0, FadeOutMs = 0, Wear = 0, InsideWear = 0, SegmentCornerSharpness = 100,
            SegmentTransparency = 100, Foreground = "#FFFFFF" };
        var size = new Size(476, 100);
        using var bitmap = new Bitmap(476, 100, PixelFormat.Format32bppPArgb);
        using var canvas = Graphics.FromImage(bitmap);
        using var renderer = new ClockRenderer();
        var display = new DisplayInfo("test", "opacity", new(-20000, -20000, 476, 100), false);
        foreach (int opacity in new[] { 100, 0, 35, 50, 100, 1, 0 })
        {
            s.BackgroundOpacity = opacity;
            renderer.Draw(canvas, size, s, new DateTime(2026, 12, 31, 8, 8, 8));
            canvas.Flush();
            Check(bitmap.GetPixel(0,0).A == (opacity * 255 + 50) / 100, "Background alpha");
            Check(bitmap.GetPixel(35,6).ToArgb() == Color.White.ToArgb(), "Solid active segment");
            Check(SettingsService.Parse(JsonSerializer.Serialize(s)).BackgroundOpacity == opacity, "Saved opacity");
            form.Apply(s, display);
            Application.DoEvents();
            Check(LayeredSurface.IsLayered(form.Handle) == (opacity < 100), "Native transparency at " + opacity);
            Check(form.Bounds == display.Bounds, "Layered placement");
        }
        form.Apply(s, display with { Bounds = new(-20000,-20000,1920,1080) });
        form.RefreshTime();
        Check(LayeredSurface.IsLayered(form.Handle) && form.Width == 1920, "Resize layered window");
        form.Apply(s, null);
        Check(!LayeredSurface.IsLayered(form.Handle) && !form.Visible, "Release hidden surface");
        Console.WriteLine("Passed background opacity and native layered window checks");
    }
}
