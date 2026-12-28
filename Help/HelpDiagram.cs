using System.Drawing.Drawing2D;

namespace DesktopClock;

// Draw examples from synthetic data, independent of the user's layout and files.
sealed class HelpDiagram : Control
{
    internal ClockHelp.Topic? Topic;
    internal HelpDiagram() { DoubleBuffered = true; ResizeRedraw = true; }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Topic == null || Width == 0) return;
        var g = e.Graphics;
        g.Clear(Color.White);
        float scale = Math.Min(Width / 630f, Height / 122f);
        g.ScaleTransform(scale, scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var font = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
        using var dark = new SolidBrush(Studio.Ink);
        using var blue = new SolidBrush(Studio.Accent);
        using var pale = new SolidBrush(Studio.Mist);
        using var line = new Pen(Color.DeepSkyBlue, 2);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        void Flow(params string[] labels)
        {
            for (int i = 0; i < 3; i++)
            {
                int x = i * 220;
                g.FillRectangle(i == 2 ? dark : pale, x, 5, 190, 94);
                g.DrawString(labels[i * 2], font, i == 2 ? Brushes.White : blue, new RectangleF(x, 12, 190, 36), center);
                g.DrawString(labels[i * 2 + 1], small, i == 2 ? Brushes.White : dark, new RectangleF(x + 4, 44, 182, 44), center);
                if (i < 2) g.DrawString("→", font, blue, x + 195, 40);
            }
        }
        if (Topic.Assistant)
            Flow("1   Copy AI guide", "Reference + examples", "2   Describe your goal", "Include a small sample", "3   Review & test", "Keep a backup");
        else if (Topic.Title == "Task panels")
            Flow("Tasks → Add", "Choose a layout", "Filter", "Apps and monitors", "Layout editor", "Drag and resize");
        else if (Topic.Chapter == "Layout editor")
        {
            g.FillRectangle(dark, 0, 0, 338, 106);
            using var grid = new Pen(Color.FromArgb(38, 70, 99));
            for (int x = 9; x < 338; x += 16) g.DrawLine(grid, x, 0, x, 106);
            for (int y = 5; y < 106; y += 16) g.DrawLine(grid, 0, y, 338, y);
            g.DrawRectangle(line, 57, 21, 224, 64);
            g.DrawString("Drag inside to move", font, Brushes.White, new RectangleF(57,21,224,64), center);
            foreach (int x in new[] {57,169,281})
                foreach (int y in new[] {21,53,85})
                    if (x != 169 || y != 53) g.FillRectangle(Brushes.DeepSkyBlue, x - 4, y - 4, 8, 8);
            g.DrawString("Corners resize both axes", font, blue, 352, 8);
            g.DrawString("Side handles resize one axis", small, dark, 352, 38);
            g.DrawString("Ctrl + drag bypasses the grid", small, dark, 352, 67);
        }
        else if (Topic.Chapter == "Mods and widgets")
        {
            if (Topic.Title.Contains("CSV"))
                Flow("CSV row", "DEMO,87.5", "Template", "{Symbol}  {Price:0.00}", "On screen", "DEMO  87.50");
            else if (Topic.Title.Contains("TXT"))
                Flow("Text file", "First line\nLast line", "Line −1", "News • {value}", "On screen", "News • Last line");
            else if (Topic.Title.Contains("Static"))
                Flow("Static text", "Enter a message", "Appearance", "Font, color, size", "Layout editor", "Drag into place");
            else Flow("Local JSON file", "{ \"cpu\": { \"temp\": 52 } }", "Template", "CPU {cpu.temp} °C", "On screen", "CPU 52 °C");
        }
        else if (Topic.Chapter == "Reference and repair")
            Flow("1   Check visibility", "Show clock • Display", "2   Isolate the issue", "Reset one element", "3   Recover", "Restore a saved copy");
        else
        {
            bool date = Topic.Title == "Date and weekday";
            var style = Topic.Title switch
            {
                "Seven Segment LED" => ClockStyle.SevenSegment,
                "Retro Flip Clock" => ClockStyle.RetroFlip,
                "Thin Minimal" => ClockStyle.ThinMinimal,
                _ => ClockStyle.ModernMinimal
            };
            using var bitmap = new Bitmap(660, 212);
            using var canvas = Graphics.FromImage(bitmap);
            using var renderer = new ClockRenderer();
            renderer.Draw(canvas, bitmap.Size, new ClockSettings { Style = style, Date = date, Weekday = date,
                Foreground = "#8CE9ED", Background = "#192639", Glow = style == ClockStyle.SevenSegment ? 42 : 0 },
                new DateTime(2026, 12, 25, 21, 45, 38));
            g.DrawImage(bitmap, 0, 0, 330, 106);
            g.DrawString(date ? "One line, two elements" : "Hours     Minutes     Seconds", font, blue, 350, 9);
            g.DrawString(date ? "Share a font and color. Move each\nlabel separately in Layout editor."
                : "Open Settings from the tray.\nThe preview follows your edits.", small, dark, 350, 42);
        }
    }
}
