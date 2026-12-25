using System.Drawing.Drawing2D;

namespace DesktopClock;

// Each style draws one 70 × 100 digit cell. The layout engine handles separators and labels.
interface IClockRenderer
{
    string Family { get; }
    void DrawDigit(Graphics g, float x, char digit, ClockRenderer resources);
}

class ModernRenderer : IClockRenderer
{
    public virtual string Family => "Segoe UI";
    protected virtual float Scale => 1.28f;

    public virtual void DrawDigit(Graphics g, float x, char digit, ClockRenderer resources)
    {
        var path = resources.Glyph(digit.ToString());
        var b = path.GetBounds();
        var cell = g.Save();
        g.TranslateTransform(x + 35 - (b.X + b.Width / 2) * Scale, 50 - (b.Y + b.Height / 2) * Scale);
        g.ScaleTransform(Scale, Scale);
        resources.Glow.Draw(g, digit.ToString(), path);
        g.FillPath(resources.Ink, path);
        g.Restore(cell);
    }
}

sealed class ThinRenderer : ModernRenderer
{
    public override string Family => "Segoe UI Light";
}

sealed class FlipClockRenderer : ModernRenderer
{
    protected override float Scale => 1.05f;

    public override void DrawDigit(Graphics g, float x, char digit, ClockRenderer resources)
    {
        if (resources.Glow.Enabled)
        {
            var state = g.Save();
            g.TranslateTransform(x, 0);
            var card = resources.Shape("card", p => p.AddRoundedRectangle(new RectangleF(2, 1, 66, 98), new SizeF(7, 7)));
            resources.Glow.Draw(g, "card", card, true);
            g.Restore(state);
        }
        g.FillRoundedRectangle(resources.Dim, new RectangleF(x + 2, 1, 66, 98), new SizeF(7, 7));
        float progress = resources.Motion.Flip;
        if (progress >= 1 || digit == resources.Previous)
            base.DrawDigit(g, x, digit, resources);
        else
        {
            // The old upper flap swings down, revealing the new lower face after edge-on.
            DrawHalf(digit, true, 1, false);
            DrawHalf(resources.Previous, false, 1, false);
            float projection = MathF.Cos(MathF.PI * progress);
            if (MathF.Abs(projection) > 0.01f)
                DrawHalf(projection > 0 ? resources.Previous : digit, projection > 0, MathF.Abs(projection), true);
        }
        g.FillRectangle(resources.Paper, x, 49, 70, 2);

        void DrawHalf(char face, bool upper, float projection, bool moving)
        {
            var state = g.Save();
            g.TranslateTransform(0, 50 * (1 - projection));
            g.ScaleTransform(1, projection);
            var half = new RectangleF(x + 2, upper ? 1 : 50, 66, 49);
            g.SetClip(half, CombineMode.Intersect);
            if (moving) g.FillRectangle(resources.Dim, half);
            base.DrawDigit(g, x, face, resources);
            if (moving)
            {
                resources.Transition.Color = Color.FromArgb((int)(165 * (1 - projection)), Color.Black);
                g.FillRectangle(resources.Transition, half);
            }
            g.Restore(state);
        }
    }
}
