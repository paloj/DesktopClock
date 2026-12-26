namespace DesktopClock;

sealed class IdentifyDisplay : Form
{
    readonly System.Windows.Forms.Timer timer = new() { Interval = 3000 };
    protected override bool ShowWithoutActivation => true;

    public IdentifyDisplay(DisplayInfo display)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(25, 25, 25);
        ForeColor = Color.White;
        Bounds = new Rectangle(display.Bounds.X + (display.Bounds.Width - 360) / 2,
            display.Bounds.Y + (display.Bounds.Height - 120) / 2, 360, 120);
        Controls.Add(new Label
        {
            Dock = DockStyle.Fill, Text = display.Name.Split(' ')[0],
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font(SystemFonts.DefaultFont.FontFamily, 32, FontStyle.Bold)
        });
        timer.Tick += (_, _) => Close();
        Shown += (_, _) => timer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}
