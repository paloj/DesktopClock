namespace DesktopClock;

sealed partial class ClockForm(Action hide) : Form
{
    readonly System.Windows.Forms.Timer timer = new();
    readonly ClockRenderer renderer = new();
    ClockSettings settings = new();

    protected override bool ShowWithoutActivation => true;

    public void Initialize()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        timer.Tick += (_, _) => RefreshTime();
        _ = Handle;
    }

    public void Apply(ClockSettings options, DisplayInfo? display)
    {
        settings = options;
        if (!settings.Enabled || display == null)
        {
            timer.Stop();
            Hide();
            renderer.Clear();
            return;
        }
        BackColor = ColorTranslator.FromHtml(settings.Background);
        TopMost = settings.TopMost;
        if (!Visible)
        {
            Position(display.Bounds);
            Show();
        }
        Position(display.Bounds);
        RefreshTime();
    }

    public static int Delay(DateTime now, bool seconds)
    {
        int interval = seconds ? 1000 : 60000;
        return interval - (int)(now.Ticks / TimeSpan.TicksPerMillisecond % interval);
    }

    public void RefreshTime()
    {
        timer.Stop();
        if (!Visible) return;
        Invalidate();
        timer.Interval = ClockMotion.At(DateTime.Now, settings).NextDelay;
        timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e) =>
        renderer.Draw(e.Graphics, ClientSize, settings, DateTime.Now);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData != Keys.Escape) return base.ProcessCmdKey(ref msg, keyData);
        hide();
        return true;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            hide();
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); renderer.Dispose(); }
        base.Dispose(disposing);
    }
}
