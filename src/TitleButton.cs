// The round "i" in the title bar, just left of the minimize button. Windows draws the title
// bar and has no way to add a button to it, so this is a small see-through window that
// stays on top of that spot and follows the main window around.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public class TitleButton : Form
{
    const int CaptionButtonBounds = 5;  // DWMWA_CAPTION_BUTTON_BOUNDS
    const int Layered = 0x80000;        // WS_EX_LAYERED
    const int ToolWindow = 0x80;        // WS_EX_TOOLWINDOW
    const int NoActivate = 0x08000000;  // WS_EX_NOACTIVATE
    const int UseAlpha = 2;             // ULW_ALPHA

    static readonly Color Blue = Color.FromArgb(0, 103, 192);

    readonly Form host;
    readonly float scale;
    readonly ToolTip tip = new ToolTip();
    bool hover;

    public TitleButton(Form host, float scale)
    {
        this.host = host;
        this.scale = scale;
        Owner = host; // stays above the main window and minimizes with it
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Cursor = Cursors.Hand;
        AccessibleName = "About";
        tip.ShowAlways = true;
        tip.SetToolTip(this, "About Controller Battery");

        host.LocationChanged += delegate { Follow(); };
        host.SizeChanged += delegate { Follow(); };
        host.VisibleChanged += delegate { Follow(); };
        host.Shown += delegate { Follow(); };
    }

    // Where the button goes. "buttons" is the minimize-to-close area, measured from the window.
    public static Rectangle Place(Rectangle window, Rectangle buttons, int width)
    {
        return new Rectangle(window.X + buttons.X - width, window.Y + buttons.Y, width, buttons.Height);
    }

    // The button as drawn: a blue circle with a white "i".
    public Bitmap Picture()
    {
        var picture = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(picture))
        using (var blue = new SolidBrush(Blue))
        {
            // Alpha 1 looks empty but still takes clicks.
            g.Clear(Color.FromArgb(hover ? 28 : 1, 0, 0, 0));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float size = 17 * scale;
            float left = (picture.Width - size) / 2;
            float top = (picture.Height - size) / 2;
            g.FillEllipse(blue, left, top, size, size);
            g.FillEllipse(Brushes.White, left + size * 0.41f, top + size * 0.18f, size * 0.18f, size * 0.18f);
            g.FillRectangle(Brushes.White, left + size * 0.42f, top + size * 0.43f, size * 0.16f, size * 0.37f);
        }
        return picture;
    }

    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams options = base.CreateParams;
            options.ExStyle |= Layered | ToolWindow | NoActivate;
            return options;
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hover = true;
        Draw();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = false;
        Draw();
    }

    void Follow()
    {
        if (IsDisposed || host.IsDisposed) return;
        if (!host.Visible)
        {
            Hide();
            return;
        }
        if (host.WindowState == FormWindowState.Minimized) return;

        Bounds = Place(host.Bounds, CaptionButtons(), (int)Math.Round(30 * scale));
        if (!Visible) Show();
        Draw();
    }

    Rectangle CaptionButtons()
    {
        Edges edges;
        if (DwmGetWindowAttribute(host.Handle, CaptionButtonBounds, out edges, Marshal.SizeOf(typeof(Edges))) == 0 &&
            edges.Right > edges.Left)
        {
            return Rectangle.FromLTRB(edges.Left, edges.Top, edges.Right, edges.Bottom);
        }
        Size one = SystemInformation.CaptionButtonSize;
        return new Rectangle(host.Width - one.Width * 3, 0, one.Width * 3, SystemInformation.CaptionHeight);
    }

    // A layered window is not painted the usual way; its whole picture is handed to Windows.
    void Draw()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
        IntPtr screen = GetDC(IntPtr.Zero);
        IntPtr memory = CreateCompatibleDC(screen);
        IntPtr image = IntPtr.Zero;
        IntPtr previous = IntPtr.Zero;
        try
        {
            using (Bitmap picture = Picture()) image = picture.GetHbitmap(Color.FromArgb(0));
            previous = SelectObject(memory, image);
            Point position = Location;
            Size size = Size;
            var source = Point.Empty;
            var blend = new Blend { SourceAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screen, ref position, ref size, memory, ref source, 0, ref blend, UseAlpha);
        }
        finally
        {
            if (image != IntPtr.Zero)
            {
                SelectObject(memory, previous);
                DeleteObject(image);
            }
            DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tip.Dispose();
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Edges
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte Operation, Flags, SourceAlpha, AlphaFormat;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Edges value, int size);

    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr window, IntPtr dc);

    [DllImport("user32.dll")]
    static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc, ref Point position, ref Size size,
        IntPtr sourceDc, ref Point source, int colorKey, ref Blend blend, int flags);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr item);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr item);
}
