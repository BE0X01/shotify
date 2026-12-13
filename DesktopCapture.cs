using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Shotfy;

internal static class DesktopCapture
{
    public static Bitmap CaptureCursorMonitor() => Capture(Screen.FromPoint(Cursor.Position).Bounds);

    public static Bitmap Capture(Rectangle desktop)
    {
        var result = new Bitmap(desktop.Width, desktop.Height, PixelFormat.Format32bppRgb);
        try
        {
            using var graphics = Graphics.FromImage(result);
            graphics.Clear(Color.Black);
            nint source = GetDC(0);
            if (source == 0) throw new System.ComponentModel.Win32Exception();
            try
            {
                nint destination = graphics.GetHdc();
                try
                {
                    foreach (Screen screen in Screen.AllScreens)
                    {
                        var area = Rectangle.Intersect(screen.Bounds, desktop);
                        if (area.Width <= 0 || area.Height <= 0) continue;
                        if (!BitBlt(destination, area.Left - desktop.Left, area.Top - desktop.Top,
                            area.Width, area.Height, source, area.Left, area.Top, 0x40CC0020))
                            throw new System.ComponentModel.Win32Exception();
                    }
                }
                finally { graphics.ReleaseHdc(destination); }
            }
            finally { ReleaseDC(0, source); }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern nint GetDC(nint window);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int ReleaseDC(nint window, nint dc);

    [System.Runtime.InteropServices.DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool BitBlt(nint destination, int x, int y, int width, int height,
        nint source, int sourceX, int sourceY, uint rasterOperation);
}

internal sealed class RegionOverlay : Form
{
    private readonly Bitmap snapshot;
    private readonly Rectangle desktop;
    private readonly bool dimBackground;
    private Point? start;
    private Point end;
    public Rectangle Selection { get; private set; }

    public RegionOverlay(Bitmap snapshot, Rectangle desktop, bool dimBackground)
    {
        this.snapshot = snapshot;
        this.desktop = desktop;
        this.dimBackground = dimBackground;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = desktop;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
    }

    protected override void OnShown(EventArgs e)
    {
        Native.SetWindowPos(Handle, (nint)(-1), desktop.X, desktop.Y, desktop.Width, desktop.Height, 0);
        base.OnShown(e);
        Activate();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keys)
    {
        if (keys != Keys.Escape) return base.ProcessCmdKey(ref message, keys);
        CancelSelection();
        return true;
    }

    private void CancelSelection()
    {
        start = null;
        Capture = false;
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private Point CurrentPoint()
    {
        Point point = Cursor.Position;
        return new Point(Math.Clamp(point.X - desktop.X, 0, desktop.Width),
            Math.Clamp(point.Y - desktop.Y, 0, desktop.Height));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            CancelSelection();
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        start = end = CurrentPoint();
        Capture = true;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!start.HasValue) return;
        end = CurrentPoint();
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !start.HasValue) return;
        end = CurrentPoint();
        Selection = DragRectangle();
        start = null;
        Capture = false;
        if (Selection.Width < 1 || Selection.Height < 1)
        {
            Invalidate();
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }

    private Rectangle DragRectangle()
    {
        Point anchor = start.GetValueOrDefault();
        return Rectangle.FromLTRB(Math.Min(anchor.X, end.X), Math.Min(anchor.Y, end.Y),
            Math.Max(anchor.X, end.X), Math.Max(anchor.Y, end.Y));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.DrawImageUnscaled(snapshot, Point.Empty);
        var selection = start.HasValue ? DragRectangle() : Rectangle.Empty;
        if (dimBackground)
        {
            using var shade = new SolidBrush(Color.FromArgb(112, 10, 16, 26));
            using var exterior = new Region(ClientRectangle);
            exterior.Exclude(selection);
            e.Graphics.FillRegion(shade, exterior);
        }

        if (!start.HasValue) return;
        using var dark = new Pen(Color.Black, 1) { DashPattern = [6, 2] };
        using var light = new Pen(Color.White, 1) { DashPattern = [3, 5], DashOffset = 5 };
        e.Graphics.DrawRectangle(dark, selection);
        e.Graphics.DrawRectangle(light, selection);
    }
}
