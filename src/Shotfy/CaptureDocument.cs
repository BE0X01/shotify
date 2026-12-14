using System.Drawing.Imaging;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace Shotfy;

internal enum EditorTool { Pen, Rectangle, Highlighter, Crop }

internal sealed class CaptureDocument : IDisposable
{
    private readonly SKBitmap source;
    private readonly List<Edit> edits = new();
    private int position;

    private abstract record Edit;
    private sealed record Stroke(EditorTool Tool, SKPoint[] Points, SKColor Color, int Width) : Edit;
    private sealed record Crop(SKRectI Area) : Edit;

    public CaptureDocument(Bitmap bitmap)
    {
        using var normalized = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppPArgb);
        using (var graphics = Graphics.FromImage(normalized))
        {
            graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            graphics.DrawImageUnscaled(bitmap, 0, 0);
        }
        source = new SKBitmap(ImageInfo(bitmap.Width, bitmap.Height));
        try { CopyPixels(normalized, source, toSkia: true); }
        catch { source.Dispose(); throw; }
    }

    public bool CanUndo => position > 0;
    public bool CanRedo => position < edits.Count;

    public void AddStroke(EditorTool tool, SKPoint[] points, SKColor color, int width) =>
        Push(new Stroke(tool, points, color, width));

    public void ApplyCrop(SKRectI area) => Push(new Crop(area));

    public void Undo() { if (CanUndo) position--; }
    public void Redo() { if (CanRedo) position++; }

    private void Push(Edit edit)
    {
        if (CanRedo) edits.RemoveRange(position, edits.Count - position);
        edits.Add(edit);
        position++;
    }

    public SKBitmap Render()
    {
        SKBitmap image = source.Copy();
        try
        {
            for (int i = 0; i < position; i++)
            {
                if (edits[i] is Crop crop)
                {
                    var area = crop.Area;
                    var clipped = new SKBitmap(ImageInfo(area.Width, area.Height));
                    using (var canvas = new SKCanvas(clipped))
                    using (var paint = new SKPaint { BlendMode = SKBlendMode.Src })
                        canvas.DrawBitmap(image, area, new SKRect(0, 0, area.Width, area.Height), paint);
                    image.Dispose();
                    image = clipped;
                }
                else if (edits[i] is Stroke stroke)
                {
                    using var canvas = new SKCanvas(image);
                    DrawStroke(canvas, stroke);
                }
            }
            return image;
        }
        catch { image.Dispose(); throw; }
    }

    private static void DrawStroke(SKCanvas canvas, Stroke stroke)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Color = stroke.Color,
            StrokeWidth = stroke.Width,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round
        };
        var first = stroke.Points[0];
        var last = stroke.Points[^1];

        if (stroke.Tool == EditorTool.Rectangle)
        {
            paint.Style = SKPaintStyle.Stroke;
            canvas.DrawRect(RectangleBetween(first, last), paint);
            return;
        }

        using var path = new SKPath();
        if (stroke.Tool == EditorTool.Highlighter)
        {
            paint.Color = new SKColor(255, 235, 0, 150);
            paint.BlendMode = SKBlendMode.Multiply;
            foreach (var mark in HighlighterMarks(stroke.Points, stroke.Width))
                path.AddRect(mark);
            canvas.DrawPath(path, paint);
            return;
        }

        if (stroke.Points.Length == 1)
        {
            canvas.DrawCircle(first, stroke.Width / 2f, paint);
            return;
        }
        paint.Style = SKPaintStyle.Stroke;
        path.MoveTo(first);
        foreach (var point in stroke.Points.AsSpan(1)) path.LineTo(point);
        canvas.DrawPath(path, paint);
    }

    internal static SKRect RectangleBetween(SKPoint first, SKPoint last) => new(
        Math.Min(first.X, last.X), Math.Min(first.Y, last.Y),
        Math.Max(first.X, last.X), Math.Max(first.Y, last.Y));

    internal static IEnumerable<SKRect> HighlighterMarks(IReadOnlyList<SKPoint> points, int width)
    {
        float halfWidth = Math.Max(2, width * .35f);
        float halfHeight = Math.Max(5, width * 1.4f);
        var previous = points[0];
        yield return Stamp(previous);
        for (int i = 1; i < points.Count; i++)
        {
            var point = points[i];
            float dx = point.X - previous.X, dy = point.Y - previous.Y;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / 2));
            for (int step = 1; step <= steps; step++)
                yield return Stamp(new SKPoint(previous.X + dx * step / steps, previous.Y + dy * step / steps));
            previous = point;
        }
        SKRect Stamp(SKPoint point) => new(point.X - halfWidth, point.Y - halfHeight, point.X + halfWidth, point.Y + halfHeight);
    }

    public static BitmapSource Preview(SKBitmap image)
    {
        var preview = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Pbgra32,
            null, image.GetPixels(), image.RowBytes * image.Height, image.RowBytes);
        preview.Freeze();
        return preview;
    }

    public static Bitmap Export(SKBitmap image)
    {
        var result = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppPArgb);
        try { CopyPixels(result, image, toSkia: false); return result; }
        catch { result.Dispose(); throw; }
    }

    private static SKImageInfo ImageInfo(int width, int height) => new(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);

    private static unsafe void CopyPixels(Bitmap bitmap, SKBitmap skia, bool toSkia)
    {
        var mode = toSkia ? ImageLockMode.ReadOnly : ImageLockMode.WriteOnly;
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), mode, bitmap.PixelFormat);
        try
        {
            for (int row = 0; row < bitmap.Height; row++)
            {
                int bytes = bitmap.Width * 4;
                var gdi = new Span<byte>((void*)(data.Scan0 + row * data.Stride), bytes);
                var sk = new Span<byte>((void*)(skia.GetPixels() + row * skia.RowBytes), bytes);
                if (toSkia) gdi.CopyTo(sk);
                else sk.CopyTo(gdi);
            }
        }
        finally { bitmap.UnlockBits(data); }
    }

    public void Dispose() => source.Dispose();
}
