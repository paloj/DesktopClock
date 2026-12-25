namespace DesktopClock;

sealed partial class ClockForm(Action hide) : Form
{
    readonly System.Windows.Forms.Timer timer = new();
    readonly ClockRenderer renderer = new();
    ClockSettings settings = new();
    LayeredSurface? surface;
    bool opaqueFallback;
    public event Action<string>? TransparencyFailed;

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
        opaqueFallback = false;
        if (!settings.Enabled || display == null)
        {
            timer.Stop();
            Hide();
            ReleaseSurface();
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
        if (settings.BackgroundOpacity < 100 && !opaqueFallback && ClientSize.Width > 0 && ClientSize.Height > 0)
        {
            try
            {
                if (surface?.Size != ClientSize)
                {
                    surface?.Dispose();
                    surface = new LayeredSurface(ClientSize);
                }
                LayeredSurface.Enable(Handle, true);
                surface.Present(Handle, renderer, settings);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or OutOfMemoryException
                or System.Runtime.InteropServices.ExternalException)
            {
                opaqueFallback = true;
                ReleaseSurface();
                Invalidate();
                TransparencyFailed?.Invoke("Showing a solid background. " + ex.Message);
            }
        }
        else
        {
            ReleaseSurface();
            Invalidate();
        }
        timer.Interval = ClockMotion.At(DateTime.Now, settings).NextDelay;
        timer.Start();
    }

    void ReleaseSurface()
    {
        if (surface == null) return;
        surface.Dispose();
        surface = null;
        LayeredSurface.Enable(Handle, false);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (surface == null)
            renderer.Draw(e.Graphics, ClientSize, opaqueFallback ? settings with { BackgroundOpacity = 100 } : settings, DateTime.Now);
    }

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
        if (disposing) { timer.Dispose(); surface?.Dispose(); renderer.Dispose(); }
        base.Dispose(disposing);
    }
}
