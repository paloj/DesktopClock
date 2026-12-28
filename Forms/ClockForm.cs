namespace DesktopClock;

sealed partial class ClockForm(Action hide) : Form
{
    readonly System.Windows.Forms.Timer timer = new();
    readonly ClockRenderer renderer = new();
    internal readonly ClockBand Band = new();
    bool useBand;
    ClockSettings settings = new();
    LayeredSurface? surface;
    bool opaqueFallback;
    long animationStart;
    long? interruptedAt;
    SummonMotion? motion;
    Action? afterFade;
    TileFrame frame;
    bool Leaving => afterFade != null;

    public void FadeAway(Action finished)
    {
        if (Leaving) return;
        if (!Summoned || !settings.SummonAnimation.Enabled || settings.SummonAnimation.FadeOut == 0)
        {
            finished();
            return;
        }
        interruptedAt = motion == null ? null : Environment.TickCount64 - animationStart;
        motion = settings.SummonAnimation;
        animationStart = Environment.TickCount64;
        afterFade = finished;
        RefreshTime();
    }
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

    public void Apply(ClockSettings options, DisplayInfo? display, bool summon = false)
    {
        bool entering = !Summoned && summon;
        Summoned = options.Dashboard && summon && display != null;
        motion = entering && Summoned && options.SummonAnimation.Enabled ? options.SummonAnimation : null;
        afterFade = null;
        interruptedAt = null;
        frame = default;
        settings = Summoned ? options with { Enabled = true, BackgroundOpacity = options.SummonOpacity } : options;
        TopMost = settings.Dashboard ? Summoned : settings.TopMost;
        pressed = null;
        Cursor = Cursors.Default;
        opaqueFallback = false;
        ConfigureTasks(display);
        useBand = settings.Enabled && display != null && ClockBand.Supports(settings);
        DoubleBuffered = !useBand && settings.BackgroundOpacity == 100;
        if (!useBand) Band.Dispose();
        if (!settings.Enabled || display == null)
        {
            timer.Stop();
            Hide();
            ReleaseSurface();
            renderer.Clear();
            tiles.Clear();
            return;
        }
        BackColor = ColorTranslator.FromHtml(settings.Background);
        if (!Visible)
        {
            Position(display.Bounds);
            Show();
        }
        Position(display.Bounds);
        if (DesktopMode) SetWindowPos(Handle, 1, 0, 0, 0, 0, 0x13); // HWND_BOTTOM, no move, size or activation
        ArrangeTiles();
        if (useBand) Invalidate();
        animationStart = Environment.TickCount64;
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
        frame = new(motion, Environment.TickCount64 - animationStart, Leaving, interruptedAt);
        if (motion != null && frame.Done(tiles.Count))
        {
            motion = null;
            frame = default;
            if (afterFade is { } finished)
            {
                afterFade = null;
                finished();
                return;
            }
        }
        if ((motion != null || settings.BackgroundOpacity < 100) && !opaqueFallback && ClientSize.Width > 0 && ClientSize.Height > 0)
        {
            try
            {
                if (surface?.Size != ClientSize)
                {
                    surface?.Dispose();
                    surface = new LayeredSurface(ClientSize);
                }
                LayeredSurface.Enable(Handle, true);
                surface.Present(Handle, renderer, settings, tiles, frame);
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
            if (useBand) Invalidate(ClockBand.Bounds(ClientSize, settings));
            else Invalidate();
        }
        timer.Interval = motion != null || tiles.Animating ? 16 : ClockMotion.At(DateTime.Now, settings).NextDelay;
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
        if (useBand && ClientSize.Width > 0 && ClientSize.Height > 0)
        {
            Band.Paint(e.Graphics, renderer, ClientSize, settings, DateTime.Now);
            return;
        }
        if (surface == null)
        {
            renderer.Draw(e.Graphics, ClientSize, opaqueFallback ? settings with { BackgroundOpacity = 100 } : settings, DateTime.Now);
            tiles.Draw(e.Graphics, renderer, frame: frame);
            if (tiles.Animating && timer.Interval > 16) timer.Interval = 16;
        }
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
        if (disposing) { DisposeTasks(); timer.Dispose(); surface?.Dispose(); Band.Dispose(); renderer.Dispose(); tiles.Clear(); }
        base.Dispose(disposing);
    }
}
