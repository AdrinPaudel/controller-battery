// Small see-through overlay in a screen corner (bottom-right unless moved). Mouse clicks pass through it,
// except while it is being moved. It is kept above a full-screen game by raising it again
// whenever the window in use has got over it (see WindowOrder). A game in exclusive full
// screen takes the whole screen for itself, and no ordinary window can be shown over that.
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
    const int CheckOnTopMs = 250;         // how soon it comes back after a game covers it

    // Layout at normal size. The whole drawing is scaled as one piece.
    const int RowHeight = 26;
    const int Edge = 6;          // above the first and below the last row
    const int Side = 8;          // left and right of a row
    const int NumberLeft = 33;
    const int BatteryLeft = 44;
    const int BatteryWidth = 20;
    const int TextLeft = 70;
    const int MarkGap = 2;
    const int HintHeight = 18;   // the "Drag to move" strip, only while moving
    const int HintGap = 4;       // between the overlay and that strip

    const int GetExStyle = -20;
    const uint KeepStyleNoFocus = 0x0033; // the same, and re-read the window styles
    const int WM_NCHITTEST = 0x0084;
    const int WM_ENTERSIZEMOVE = 0x0231;
    const int WM_EXITSIZEMOVE = 0x0232;
    const int HTCAPTION = 2;

    static readonly StringFormat Tight = CreateTightFormat();
    static readonly Font PercentFont = new Font("Segoe UI Semibold", 14.5f, GraphicsUnit.World);
    static readonly Font NumberFont = new Font("Segoe UI", 11f, GraphicsUnit.World);
    static readonly Font HintFont = new Font("Segoe UI", 11f, GraphicsUnit.World);

    readonly float screenScale = Icons.ScreenScale();
    float scale;
    List<Badge> badges = new List<Badge>();
    string shapedFor;
    int rowsTop, rowsHeight, stripTop, stripHeight; // pixels inside the window
    OverlayPosition position = OverlayPosition.Default;
    IList<Reading> shown = new List<Reading>();
    PopupChoices shownChoices;
    bool moveMode;
    bool dragging;
    readonly Timer onTop = new Timer();

    // Called with the new place when the user lets go after dragging the overlay.
    public Action<OverlayPosition> Moved;

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    static extern int SetWindowLong(IntPtr window, int index, int value);

    public Overlay()
    {
        Text = "Controller Battery overlay";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(22, 22, 26);
        Opacity = PopupChoices.DefaultOpacity / 100.0;
        DoubleBuffered = true;
        scale = screenScale;
        onTop.Interval = CheckOnTopMs;
        onTop.Tick += delegate { RaiseIfCoveredBy(WindowOrder.OtherAppInFront()); };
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
            parameters.ExStyle |= ToolWindow | Layered | NoActivate | Topmost;
            if (!moveMode) parameters.ExStyle |= ClickThrough;
            return parameters;
        }
    }

    public void Display(IList<Reading> readings, PopupChoices choices)
    {
        shown = readings;
        shownChoices = choices;
        Redraw(true);
    }

    // While moving, the overlay is clickable and can be dragged. It shows two example
    // controllers when nothing is ticked or connected, so there is always something to grab.
    public void SetMoveMode(bool on)
    {
        if (moveMode == on) return;
        moveMode = on;
        SetClickThrough(!on);
        if (shownChoices != null) Redraw(false);
    }

    public bool MoveMode
    {
        get { return moveMode; }
    }

    void Redraw(bool bringToFront)
    {
        badges = Badges(shown, shownChoices);
        if (badges.Count == 0 && moveMode) badges = Examples();
        if (badges.Count == 0)
        {
            Hide();
            return;
        }

        scale = screenScale * shownChoices.Size / 100f;
        Opacity = shownChoices.Opacity / 100.0;
        position = shownChoices.Position;
        Place();
        if (!Visible) Show();
        if (bringToFront) Raise();
        Invalidate();
    }

    // Back above the other window, if that one has got over the overlay.
    public void RaiseIfCoveredBy(IntPtr other)
    {
        if (WindowOrder.Covers(other, Handle)) Raise();
    }

    // To the top of the always-on-top windows, without taking focus from the game.
    void Raise()
    {
        SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, KeepPlaceNoFocus);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        onTop.Enabled = Visible; // nothing to keep on top while hidden
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) onTop.Dispose();
        base.Dispose(disposing);
    }

    void SetClickThrough(bool on)
    {
        if (!IsHandleCreated) return;
        int style = GetWindowLong(Handle, GetExStyle);
        SetWindowLong(Handle, GetExStyle, on ? style | ClickThrough : style & ~ClickThrough);
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, KeepStyleNoFocus);
    }

    public static List<Badge> Examples()
    {
        return new List<Badge>
        {
            Badge.From(new Reading("USB", "80%", "Charging"), 1),
            Badge.From(new Reading("Bluetooth", "40%", "Not charging"), 2)
        };
    }

    protected override void WndProc(ref Message message)
    {
        if (moveMode && message.Msg == WM_NCHITTEST)
        {
            message.Result = new IntPtr(HTCAPTION); // Windows moves the window itself
            return;
        }
        base.WndProc(ref message);
        if (message.Msg == WM_ENTERSIZEMOVE) dragging = true;
        if (message.Msg == WM_EXITSIZEMOVE)
        {
            dragging = false;
            if (moveMode) FinishMove();
        }
    }

    // Works out the corner and gaps for where it was dropped, and moves it to the snapped place.
    void FinishMove()
    {
        var rows = new Rectangle(Bounds.X, Bounds.Y + rowsTop, Bounds.Width, rowsHeight); // without the strip
        Screen screen = Screen.FromRectangle(rows);
        string monitor = screen.Primary ? null : screen.DeviceName;
        position = OverlayPosition.Of(rows, screen.WorkingArea, screenScale, monitor);
        Place();
        if (Moved != null) Moved(position);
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

    // The overlay itself always sits where it normally does. While moving, a small "Drag to move"
    // strip is added below it (above it when there is no room below), so nothing else shifts.
    void Place()
    {
        SizeF content = ContentSize(badges);
        var rowsSize = new Size((int)Math.Ceiling(content.Width * scale), (int)Math.Ceiling(content.Height * scale));
        Screen screen = ScreenOf(position);
        Rectangle rows = position.BoundsFor(screen.WorkingArea, rowsSize, screenScale);

        int gap = moveMode ? (int)Math.Ceiling(HintGap * scale) : 0;
        stripHeight = moveMode ? (int)Math.Ceiling(HintHeight * scale) : 0;
        int extra = moveMode ? gap + stripHeight : 0;
        bool above = moveMode && rows.Bottom + extra > screen.Bounds.Bottom;
        rowsTop = above ? extra : 0;
        rowsHeight = rowsSize.Height;
        stripTop = above ? 0 : rowsHeight + gap;

        var size = new Size(rows.Width, rows.Height + extra);
        if (!dragging) Bounds = new Rectangle(rows.X, rows.Y - rowsTop, size.Width, size.Height);

        string shapeKey = size + " " + rowsTop + " " + stripHeight;
        if (shapeKey == shapedFor) return;
        shapedFor = shapeKey;
        using (var shape = new GraphicsPath())
        {
            AddBox(shape, new RectangleF(0, rowsTop, size.Width, rowsHeight), 11 * scale);
            if (moveMode) AddBox(shape, new RectangleF(0, stripTop, size.Width, stripHeight), 9 * scale);
            Region old = Region;
            Region = new Region(shape);
            if (old != null) old.Dispose();
        }
    }

    static void AddBox(GraphicsPath shape, RectangleF box, float radius)
    {
        using (GraphicsPath one = Icons.RoundedBox(box, radius))
        {
            shape.AddPath(one, false);
        }
    }

    // The screen the position was chosen on; the main one if that screen is gone.
    static Screen ScreenOf(OverlayPosition place)
    {
        if (place.Monitor != null)
            foreach (Screen screen in Screen.AllScreens)
                if (screen.DeviceName == place.Monitor) return screen;
        return Screen.PrimaryScreen;
    }

    static float HintWidth()
    {
        using (var scratch = new Bitmap(1, 1))
        using (Graphics g = Graphics.FromImage(scratch))
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            return g.MeasureString(HintText, HintFont, PointF.Empty, Tight).Width;
        }
    }

    const string HintText = "Drag to move";

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        g.TranslateTransform(0, rowsTop);
        g.ScaleTransform(scale, scale);
        for (int i = 0; i < badges.Count; i++)
            DrawRow(g, badges[i], Edge + i * RowHeight + RowHeight / 2f);
        g.ResetTransform();

        if (!moveMode) return;
        Outline(g, new RectangleF(1, rowsTop + 1, Width - 2, rowsHeight - 2), 11 * scale);
        Outline(g, new RectangleF(1, stripTop + 1, Width - 2, stripHeight - 2), 9 * scale);
        g.TranslateTransform(0, stripTop);
        g.ScaleTransform(scale, scale);
        DrawText(g, HintText, HintFont, Color.DeepSkyBlue, (Width / scale - HintWidth()) / 2, HintHeight / 2f);
        g.ResetTransform();
    }

    void Outline(Graphics g, RectangleF box, float radius)
    {
        using (var pen = new Pen(Color.DeepSkyBlue, Math.Max(2f, 2f * scale)))
        using (GraphicsPath shape = Icons.RoundedBox(box, radius))
        {
            g.DrawPath(pen, shape);
        }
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
