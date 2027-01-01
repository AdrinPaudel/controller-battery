// Where the overlay sits: the nearest screen corner and the gap from that corner's two edges.
// Gaps are counted at normal screen scaling, so the same place works on any resolution.
using System;
using System.Drawing;

public sealed class OverlayPosition
{
    public const int TopLeft = 0;
    public const int TopRight = 1;
    public const int BottomLeft = 2;
    public const int BottomRight = 3;

    public const int DefaultGap = 14; // where the overlay starts: bottom-right, this far from both edges
    public const int SnapRange = 24;  // a gap smaller than this is set to the default one when it is let go

    public static readonly OverlayPosition Default =
        new OverlayPosition(BottomRight, DefaultGap, DefaultGap, null);

    public readonly int Corner;
    public readonly int GapX;       // from the left or right edge, whichever the corner is on
    public readonly int GapY;       // from the top or bottom edge
    public readonly string Monitor; // device name of the screen, null for the main one

    public OverlayPosition(int corner, int gapX, int gapY, string monitor)
    {
        Corner = Math.Max(TopLeft, Math.Min(BottomRight, corner));
        GapX = Math.Max(0, gapX);
        GapY = Math.Max(0, gapY);
        Monitor = string.IsNullOrEmpty(monitor) ? null : monitor;
    }

    bool OnRight { get { return Corner == TopRight || Corner == BottomRight; } }
    bool OnBottom { get { return Corner == BottomLeft || Corner == BottomRight; } }

    // The box of the given size inside the usable part of a screen. Never leaves the screen,
    // even when the screen is smaller than the one the position was chosen on.
    public Rectangle BoundsFor(Rectangle area, Size size, float scale)
    {
        int gapX = (int)Math.Round(GapX * scale);
        int gapY = (int)Math.Round(GapY * scale);
        int x = OnRight ? area.Right - size.Width - gapX : area.Left + gapX;
        int y = OnBottom ? area.Bottom - size.Height - gapY : area.Top + gapY;
        x = Math.Max(area.Left, Math.Min(Math.Max(area.Left, area.Right - size.Width), x));
        y = Math.Max(area.Top, Math.Min(Math.Max(area.Top, area.Bottom - size.Height), y));
        return new Rectangle(new Point(x, y), size);
    }

    // The position for a box that was dragged to these bounds: the corner it is nearest to.
    public static OverlayPosition Of(Rectangle bounds, Rectangle area, float scale, string monitor)
    {
        bool right = bounds.Left + bounds.Width / 2 > area.Left + area.Width / 2;
        bool bottom = bounds.Top + bounds.Height / 2 > area.Top + area.Height / 2;
        int gapX = Units(right ? area.Right - bounds.Right : bounds.Left - area.Left, scale);
        int gapY = Units(bottom ? area.Bottom - bounds.Bottom : bounds.Top - area.Top, scale);
        int corner = (bottom ? 2 : 0) + (right ? 1 : 0);
        return new OverlayPosition(corner, Snap(gapX), Snap(gapY), monitor);
    }

    static int Units(int pixels, float scale)
    {
        return (int)Math.Round(Math.Max(0, pixels) / scale);
    }

    static int Snap(int gap)
    {
        return gap < SnapRange ? DefaultGap : gap;
    }
}
