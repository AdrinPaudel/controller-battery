// Drawings used by the window, the tray icon and the popup.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static class Icons
{
    public static float ScreenScale()
    {
        using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
        {
            return screen.DpiX / 96f;
        }
    }

    static Icon app;

    // Created once per run, so the icon handle is left for Windows to free on exit.
    public static Icon App()
    {
        return app ?? (app = DrawApp());
    }

    static Icon DrawApp()
    {
        using (var image = new Bitmap(32, 32))
        using (Graphics g = Graphics.FromImage(image))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawGamepad(g, new RectangleF(0, 5, 32, 22), Color.FromArgb(0, 112, 209), Color.White);
            return Icon.FromHandle(image.GetHicon());
        }
    }

    public static void DrawGamepad(Graphics g, RectangleF area, Color body, Color detail)
    {
        float x = area.X, y = area.Y, w = area.Width, h = area.Height;
        using (var fill = new SolidBrush(body))
        using (var dots = new SolidBrush(detail))
        using (var cross = new Pen(detail, w * 0.07f))
        {
            g.FillEllipse(fill, x, y + h * 0.2f, w * 0.42f, h * 0.8f);           // left grip
            g.FillEllipse(fill, x + w * 0.58f, y + h * 0.2f, w * 0.42f, h * 0.8f); // right grip
            g.FillEllipse(fill, x + w * 0.06f, y, w * 0.38f, h * 0.6f);
            g.FillEllipse(fill, x + w * 0.56f, y, w * 0.38f, h * 0.6f);
            g.FillRectangle(fill, x + w * 0.22f, y + h * 0.06f, w * 0.56f, h * 0.58f);

            float cx = x + w * 0.25f, cy = y + h * 0.4f, arm = w * 0.1f;
            g.DrawLine(cross, cx - arm, cy, cx + arm, cy);
            g.DrawLine(cross, cx, cy - arm, cx, cy + arm);
            g.FillEllipse(dots, x + w * 0.65f, y + h * 0.4f, w * 0.09f, w * 0.09f);
            g.FillEllipse(dots, x + w * 0.76f, y + h * 0.24f, w * 0.09f, w * 0.09f);
        }
    }

    public static void DrawBolt(Graphics g, RectangleF a, Color color)
    {
        var points = new[]
        {
            new PointF(a.X + a.Width * 0.65f, a.Y),
            new PointF(a.X, a.Y + a.Height * 0.58f),
            new PointF(a.X + a.Width * 0.45f, a.Y + a.Height * 0.58f),
            new PointF(a.X + a.Width * 0.35f, a.Bottom),
            new PointF(a.Right, a.Y + a.Height * 0.4f),
            new PointF(a.X + a.Width * 0.55f, a.Y + a.Height * 0.4f)
        };
        using (var fill = new SolidBrush(color)) g.FillPolygon(fill, points);
    }

    public static void DrawTick(Graphics g, RectangleF a, Color color)
    {
        using (var pen = new Pen(color, 2.5f))
        {
            g.DrawLines(pen, new[]
            {
                new PointF(a.X, a.Y + a.Height * 0.55f),
                new PointF(a.X + a.Width * 0.35f, a.Bottom),
                new PointF(a.Right, a.Y)
            });
        }
    }

    public static GraphicsPath RoundedBox(RectangleF box, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(box.X, box.Y, d, d, 180, 90);
        path.AddArc(box.Right - d, box.Y, d, d, 270, 90);
        path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
        path.AddArc(box.X, box.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
