// Small see-through popup in the bottom-right corner. Mouse clicks pass through it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Overlay : Form
{
    const int ClickThrough = 0x00000020;  // WS_EX_TRANSPARENT
    const int ToolWindow = 0x00000080;    // keeps it out of Alt+Tab
    const int Layered = 0x00080000;
    const int NoActivate = 0x08000000;    // never steals focus from a game
    const int Topmost = 0x00000008;
    const uint KeepPlaceNoFocus = 0x0013; // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE

    // Layout at normal size. The whole drawing is scaled as one piece.
    const int RowHeight = 26;
    const int Edge = 6;          // above the first and below the last row
    const int Side = 8;          // left and right of a row
    const int NumberLeft = 33;
    const int BatteryLeft = 44;
    const int BatteryWidth = 20;
    const int TextLeft = 70;
    const int MarkGap = 2;
    const int ScreenMargin = 14;

    static readonly StringFormat Tight = CreateTightFormat();
    static readonly Font PercentFont = new Font("Segoe UI Semibold", 14.5f, GraphicsUnit.World);
    static readonly Font NumberFont = new Font("Segoe UI", 11f, GraphicsUnit.World);

    readonly float screenScale = Icons.ScreenScale();
    float scale;
    List<Badge> badges = new List<Badge>();
    Size shapedFor;

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    public Overlay()
    {
        Text = "Controller Battery overlay";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(22, 22, 26);
        Opacity = 0.82;
        DoubleBuffered = true;
        scale = screenScale;
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= ClickThrough | ToolWindow | Layered | NoActivate | Topmost;
            return parameters;
        }
    }

    public void Display(IList<Reading> readings, PopupChoices choices)
    {
        badges = Badges(readings, choices);
        if (badges.Count == 0)
        {
            Hide();
            return;
        }

        scale = screenScale * choices.Size / 100f;
        Place();
        if (!Visible) Show();
        SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, KeepPlaceNoFocus); // back on top
        Invalidate();
    }

    // The ticked controllers, keeping the numbers they have in the window.
    public static List<Badge> Badges(IList<Reading> readings, PopupChoices choices)
    {
        var next = new List<Badge>();
        for (int i = 0; i < readings.Count; i++)
        {
            Reading reading = readings[i];
            if (reading.Connection != Reading.NoConnection && choices.IsOn(reading.Id))
                next.Add(Badge.From(reading, i + 1));
        }
        return next;
    }

    // Popup size at normal scale: as wide as its longest row, no spare space.
    public static SizeF ContentSize(IList<Badge> rows)
    {
        float width = 0;
        using (var scratch = new Bitmap(1, 1))
        using (Graphics g = Graphics.FromImage(scratch))
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            foreach (Badge badge in rows)
            {
                float end = TextLeft + TextWidth(g, badge.Label);
                float mark = MarkWidth(badge);
                if (mark > 0) end += MarkGap + mark;
                width = Math.Max(width, end + Side);
            }
        }
        return new SizeF(width, RowHeight * rows.Count + Edge * 2);
    }

    void Place()
    {
        SizeF content = ContentSize(badges);
        var size = new Size((int)Math.Ceiling(content.Width * scale), (int)Math.Ceiling(content.Height * scale));
        int margin = (int)Math.Round(ScreenMargin * screenScale);
        Rectangle area = Screen.PrimaryScreen.WorkingArea;
        Bounds = new Rectangle(area.Right - size.Width - margin, area.Bottom - size.Height - margin,
            size.Width, size.Height);

        if (size == shapedFor) return;
        shapedFor = size;
        using (GraphicsPath shape = Icons.RoundedBox(new RectangleF(0, 0, size.Width, size.Height), 11 * scale))
        {
            Region old = Region;
            Region = new Region(shape);
            if (old != null) old.Dispose();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.ScaleTransform(scale, scale);

        for (int i = 0; i < badges.Count; i++)
            DrawRow(g, badges[i], Edge + i * RowHeight + RowHeight / 2f);
    }

    // One controller: pad icon and number, battery, level, charging mark.
    void DrawRow(Graphics g, Badge badge, float middle)
    {
        Icons.DrawGamepad(g, new RectangleF(Side, middle - 7.5f, 22, 15), Color.Gainsboro, BackColor);
        DrawText(g, badge.Number.ToString(), NumberFont, Color.Silver, NumberLeft, middle);
        DrawBattery(g, badge, new RectangleF(BatteryLeft, middle - 5.5f, BatteryWidth, 11));
        DrawText(g, badge.Label, PercentFont, Color.White, TextLeft, middle);

        // The mark sits right after the text, whatever its length.
        float left = TextLeft + TextWidth(g, badge.Label) + MarkGap;
        if (badge.Charging) Icons.DrawBolt(g, new RectangleF(left, middle - 7.5f, 9, 15), Color.Gold);
        else if (badge.Full) Icons.DrawTick(g, new RectangleF(left, middle - 5, 13, 10), Color.LimeGreen);
        else if (badge.Level < 0) DrawText(g, "!", PercentFont, Color.Orange, left, middle);
    }

    static float MarkWidth(Badge badge)
    {
        if (badge.Charging) return 9;
        if (badge.Full) return 13;
        return badge.Level < 0 ? 6 : 0;
    }

    static void DrawBattery(Graphics g, Badge badge, RectangleF body)
    {
        using (var outline = new Pen(Color.Gainsboro, 1.3f))
        using (GraphicsPath shape = Icons.RoundedBox(body, 2.5f))
        {
            g.DrawPath(outline, shape);
        }
        g.FillRectangle(Brushes.Gainsboro, body.Right + 1, body.Y + 3, 2, body.Height - 6);

        if (badge.Level <= 0) return;
        float width = (body.Width - 4) * badge.Level / 100f;
        using (var fill = new SolidBrush(badge.Color))
        {
            g.FillRectangle(fill, body.X + 2, body.Y + 2, width, body.Height - 4);
        }
    }

    static void DrawText(Graphics g, string text, Font font, Color color, float left, float middle)
    {
        using (var brush = new SolidBrush(color))
        {
            g.DrawString(text, font, brush, new PointF(left, middle), Tight);
        }
    }

    static float TextWidth(Graphics g, string text)
    {
        return g.MeasureString(text, PercentFont, PointF.Empty, Tight).Width;
    }

    // Text without the extra padding Windows normally adds around it.
    static StringFormat CreateTightFormat()
    {
        var format = new StringFormat(StringFormat.GenericTypographic);
        format.LineAlignment = StringAlignment.Center;
        return format;
    }
}
