namespace DesktopClock;

// Both windows sample the same timeline, even if a frame was skipped.
readonly record struct ClockMotion(int NextDelay, float Rise, float Fall, float Flip,
    int FlickerDigit, int FlickerSeed, float Dip)
{
    public static ClockMotion At(DateTime now, ClockSettings s)
    {
        int next = ClockForm.Delay(now, s.Seconds);
        int elapsed = (s.Seconds ? 1000 : 60000) - next;
        const int frame = 30;
        float Progress(int duration)
        {
            if (elapsed >= duration) return 1;
            next = Math.Min(next, Math.Min(frame, duration - elapsed));
            return (float)elapsed / duration;
        }

        float rise = 1, fall = 1, flip = 1, dip = 0;
        int index = -1, seed = 0;
        if (s.Style == ClockStyle.RetroFlip && s.FlipSpeed > 0)
            flip = Progress(800 - 7 * s.FlipSpeed);
        if (s.Style == ClockStyle.SevenSegment)
        {
            rise = Progress(s.FadeInMs);
            fall = Progress(s.FadeOutMs);
            fall = 1 - (1 - fall) * (1 - fall);
            if (s.Flicker > 0)
            {
                // One brief drop on a single lit bar, with a quiet interval between events.
                long ms = now.Ticks / TimeSpan.TicksPerMillisecond;
                int period = 5200 - 40 * s.Flicker;
                var random = new Random(unchecked((int)(ms / period)));
                int start = random.Next(150, period - 300);
                int age = (int)(ms % period) - start;
                int length = random.Next(130, 241);
                if (age < 0) next = Math.Min(next, -age);
                else if (age < length)
                {
                    next = Math.Min(next, Math.Min(frame, length - age));
                    index = random.Next(s.Seconds ? 6 : 4);
                    seed = random.Next();
                    dip = 0.008f * s.Flicker * MathF.Sin(MathF.PI * age / length);
                }
                else next = Math.Min(next, period - (int)(ms % period));
            }
        }
        return new(next, rise, fall, flip, index, seed, dip);
    }
}
