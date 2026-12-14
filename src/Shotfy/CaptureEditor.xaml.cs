using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Forms.Integration;
using SkiaSharp;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using PathShape = System.Windows.Shapes.Path;
using Point = System.Windows.Point;
using RadioButton = System.Windows.Controls.RadioButton;
using RectangleShape = System.Windows.Shapes.Rectangle;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfCanvas = System.Windows.Controls.Canvas;

namespace Shotfy;

internal partial class CaptureEditor : Window
{
    private const double HandleSize = 8;
    private const double HandleHitSize = 10;
    private const double CropActionGap = 8;
    private const double CropActionSpace = 40;
    private static readonly Brush CropShade = new SolidColorBrush(Color.FromArgb(135, 16, 24, 32));
    private static readonly Brush CropOutline = new SolidColorBrush(Color.FromRgb(31, 125, 160));
    private readonly CaptureDocument document;
    private readonly Func<Settings> getSettings;
    private readonly DateTimeOffset capturedAt;
    private readonly List<SKPoint> points = new();
    private SKBitmap rendered = null!;
    private EditorTool tool;
    private SKColor color = new(25, 25, 25);
    private SKColor gestureColor;
    private int gestureWidth;
    private RadioButton? selectedChip;
    private Rect? cropArea;
    private Rect cropOrigin;
    private Point dragStart;
    private CropHandle activeHandle;
    private bool saving;
    private bool closed;
    private Polyline? strokePreview;

    internal enum CropHandle { None, TopLeft, Top, TopRight, Right, BottomRight, Bottom, BottomLeft, Left, Move }
    private sealed record DialogOwner(nint Handle) : System.Windows.Forms.IWin32Window;

    public CaptureEditor(Bitmap image, DateTimeOffset capturedAt, Func<Settings> getSettings)
    {
        this.capturedAt = capturedAt;
        this.getSettings = getSettings;
        document = new CaptureDocument(image);
        try
        {
            InitializeComponent();
            ElementHost.EnableModelessKeyboardInterop(this);
            PenTool.IsChecked = true;
            BlackChip.IsChecked = true;
            RefreshImage();
        }
        catch
        {
            rendered?.Dispose();
            document.Dispose();
            throw;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        rendered.Dispose();
        document.Dispose();
        base.OnClosed(e);
    }

    private void RefreshImage()
    {
        var image = document.Render();
        rendered?.Dispose();
        rendered = image;
        PixelSurface.Width = image.Width;
        PixelSurface.Height = image.Height;
        PreviewImage.Source = CaptureDocument.Preview(image);
        UndoButton.IsEnabled = document.CanUndo;
        RedoButton.IsEnabled = document.CanRedo;
        cropArea = tool == EditorTool.Crop ? InitialCrop() : null;
        DrawOverlay();
    }

    private void SelectTool(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string name } || !Enum.TryParse(name, out EditorTool next))
            return;
        tool = next;
        if (rendered is null) return;
        CancelGesture();
        cropArea = tool == EditorTool.Crop ? InitialCrop() : null;
        DrawOverlay();
    }

    private void SelectColor(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string hex } chip) return;
        var selected = (Color)ColorConverter.ConvertFromString(hex);
        color = new SKColor(selected.R, selected.G, selected.B);
        selectedChip = chip;
    }

    private void ChooseColor(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.ColorDialog
        {
            Color = System.Drawing.Color.FromArgb(color.Red, color.Green, color.Blue),
            FullOpen = true
        };
        if (dialog.ShowDialog(new DialogOwner(new WindowInteropHelper(this).Handle)) != System.Windows.Forms.DialogResult.OK)
        {
            if (selectedChip is not null) selectedChip.IsChecked = true;
            return;
        }
        color = new SKColor(dialog.Color.R, dialog.Color.G, dialog.Color.B);
        selectedChip = CustomChip;
        CustomSwatch.Fill = Ink(color);
        CustomSwatch.Visibility = Visibility.Visible;
    }

    private void PreviewDown(object sender, MouseButtonEventArgs e)
    {
        if (saving) return;
        var point = Pointer(e);
        if (tool == EditorTool.Crop)
        {
            if (cropArea is not Rect area) return;
            activeHandle = HitCrop(area, point);
            if (activeHandle == CropHandle.None) return;
            cropOrigin = area;
            dragStart = point;
        }
        else
        {
            gestureColor = color;
            gestureWidth = (int)StrokeSize.Value;
            points.Add(new SKPoint((float)point.X, (float)point.Y));
        }

        if (!Overlay.CaptureMouse()) CancelGesture();
        DrawOverlay();
        e.Handled = true;
    }

    private void PreviewMove(object sender, MouseEventArgs e)
    {
        var point = Pointer(e);
        if (activeHandle != CropHandle.None)
        {
            cropArea = AdjustCrop(cropOrigin, activeHandle, point - dragStart, rendered.Width, rendered.Height);
            DrawOverlay();
        }
        else if (points.Count > 0)
        {
            AddPoint(point);
            if (tool == EditorTool.Pen && strokePreview is not null)
                strokePreview.Points.Add(point);
            else
                DrawOverlay();
        }
        else
        {
            Overlay.Cursor = cropArea is Rect area ? CropCursor(HitCrop(area, point)) : System.Windows.Input.Cursors.Cross;
        }
    }

    private void PreviewUp(object sender, MouseButtonEventArgs e)
    {
        if (!Overlay.IsMouseCaptured) return;
        var point = Pointer(e);
        if (activeHandle != CropHandle.None)
        {
            cropArea = AdjustCrop(cropOrigin, activeHandle, point - dragStart, rendered.Width, rendered.Height);
            activeHandle = CropHandle.None;
            Overlay.ReleaseMouseCapture();
            DrawOverlay();
        }
        else if (points.Count > 0)
        {
            AddPoint(point);
            if (tool != EditorTool.Rectangle || points[0] != points[^1])
                document.AddStroke(tool, points.ToArray(), gestureColor, gestureWidth);
            points.Clear();
            Overlay.ReleaseMouseCapture();
            RefreshImage();
        }
        e.Handled = true;
    }

    private void PreviewLostCapture(object sender, MouseEventArgs e)
    {
        if (points.Count == 0 && activeHandle == CropHandle.None) return;
        CancelGesture();
        DrawOverlay();
    }

    private void CancelGesture()
    {
        if (activeHandle != CropHandle.None) cropArea = cropOrigin;
        activeHandle = CropHandle.None;
        points.Clear();
        if (Overlay.IsMouseCaptured) Overlay.ReleaseMouseCapture();
    }

    private Point Pointer(MouseEventArgs e)
    {
        var point = e.GetPosition(Overlay);
        return new Point(Math.Clamp(point.X, 0, rendered.Width), Math.Clamp(point.Y, 0, rendered.Height));
    }

    private void AddPoint(Point point)
    {
        var next = new SKPoint((float)point.X, (float)point.Y);
        if (next == points[^1]) return;
        if (tool == EditorTool.Rectangle && points.Count == 2) points[1] = next;
        else points.Add(next);
    }

    private Rect InitialCrop() => new(0, 0, rendered.Width, rendered.Height);

    internal static Rect AdjustCrop(Rect origin, CropHandle handle, Vector delta, double width, double height)
    {
        if (handle == CropHandle.Move)
            return new Rect(Math.Clamp(origin.X + delta.X, 0, width - origin.Width),
                Math.Clamp(origin.Y + delta.Y, 0, height - origin.Height), origin.Width, origin.Height);

        double left = origin.Left, top = origin.Top, right = origin.Right, bottom = origin.Bottom;
        if (handle is CropHandle.Left or CropHandle.TopLeft or CropHandle.BottomLeft)
            left = Math.Clamp(left + delta.X, 0, right - 1);
        if (handle is CropHandle.Right or CropHandle.TopRight or CropHandle.BottomRight)
            right = Math.Clamp(right + delta.X, left + 1, width);
        if (handle is CropHandle.Top or CropHandle.TopLeft or CropHandle.TopRight)
            top = Math.Clamp(top + delta.Y, 0, bottom - 1);
        if (handle is CropHandle.Bottom or CropHandle.BottomLeft or CropHandle.BottomRight)
            bottom = Math.Clamp(bottom + delta.Y, top + 1, height);
        return new Rect(new Point(left, top), new Point(right, bottom));
    }

    private static IEnumerable<(CropHandle Handle, Point Center)> Handles(Rect area)
    {
        double x = area.X + area.Width / 2, y = area.Y + area.Height / 2;
        yield return (CropHandle.TopLeft, area.TopLeft);
        yield return (CropHandle.TopRight, area.TopRight);
        yield return (CropHandle.BottomRight, area.BottomRight);
        yield return (CropHandle.BottomLeft, area.BottomLeft);
        yield return (CropHandle.Top, new Point(x, area.Top));
        yield return (CropHandle.Right, new Point(area.Right, y));
        yield return (CropHandle.Bottom, new Point(x, area.Bottom));
        yield return (CropHandle.Left, new Point(area.Left, y));
    }

    private CropHandle HitCrop(Rect area, Point point)
    {
        double nearest = Math.Pow(HandleHitSize / Scale, 2);
        var hit = CropHandle.None;
        foreach (var (handle, center) in Handles(area))
        {
            double distance = (center - point).LengthSquared;
            if (distance >= nearest) continue;
            (hit, nearest) = (handle, distance);
        }
        return hit == CropHandle.None && area.Contains(point) ? CropHandle.Move : hit;
    }

    private static System.Windows.Input.Cursor CropCursor(CropHandle handle) => handle switch
    {
        CropHandle.TopLeft or CropHandle.BottomRight => System.Windows.Input.Cursors.SizeNWSE,
        CropHandle.TopRight or CropHandle.BottomLeft => System.Windows.Input.Cursors.SizeNESW,
        CropHandle.Top or CropHandle.Bottom => System.Windows.Input.Cursors.SizeNS,
        CropHandle.Left or CropHandle.Right => System.Windows.Input.Cursors.SizeWE,
        CropHandle.Move => System.Windows.Input.Cursors.SizeAll,
        _ => System.Windows.Input.Cursors.Arrow
    };

    private double Scale => Math.Clamp(Math.Min(ImageFit.ActualWidth / rendered.Width,
        ImageFit.ActualHeight / rendered.Height), .001, 1);

    private void ImageFitChanged(object sender, SizeChangedEventArgs e)
    {
        if (rendered is not null) DrawOverlay();
    }

    private void CropLayoutUpdated(object? sender, EventArgs e) => PositionCropActions();

    private void PositionCropActions()
    {
        if (cropArea is not Rect area || !CropActions.IsVisible || CropActions.ActualWidth == 0) return;
        var anchor = PixelSurface.TranslatePoint(new Point(area.Left + area.Width / 2, area.Bottom), CropActionLayer);
        CropActionPosition.X = Math.Clamp(anchor.X - CropActions.ActualWidth / 2, 0,
            Math.Max(0, CropActionLayer.ActualWidth - CropActions.ActualWidth));
        CropActionPosition.Y = anchor.Y + CropActionGap;
    }

    private void DrawOverlay()
    {
        Overlay.Children.Clear();
        strokePreview = null;
        CropActions.Visibility = cropArea.HasValue ? Visibility.Visible : Visibility.Collapsed;
        ImageFit.Margin = new Thickness(0, 0, 0, cropArea.HasValue ? CropActionSpace : 0);
        if (cropArea is Rect area)
        {
            var target = new RectangleGeometry(area);
            var canvas = new RectangleGeometry(new Rect(0, 0, rendered.Width, rendered.Height));
            Overlay.Children.Add(new PathShape
            {
                Data = new CombinedGeometry(GeometryCombineMode.Exclude, canvas, target),
                Fill = CropShade,
                IsHitTestVisible = false
            });
            AddBox(area, null, CropOutline, 1 / Scale);
            double size = HandleSize / Scale;
            foreach (var (_, center) in Handles(area))
            {
                double x = Math.Clamp(center.X - size / 2, 0, Math.Max(0, rendered.Width - size));
                double y = Math.Clamp(center.Y - size / 2, 0, Math.Max(0, rendered.Height - size));
                AddBox(new Rect(x, y, size, size), Brushes.White, CropOutline, 1 / Scale);
            }
            PositionCropActions();
            return;
        }

        if (points.Count == 0) return;
        var brush = Ink(gestureColor);
        if (tool == EditorTool.Rectangle)
        {
            var bounds = CaptureDocument.RectangleBetween(points[0], points[^1]);
            Overlay.Children.Add(new PathShape
            {
                Data = new RectangleGeometry(ToRect(bounds)),
                Stroke = brush, StrokeThickness = gestureWidth, IsHitTestVisible = false
            });
        }
        else if (tool == EditorTool.Highlighter)
        {
            var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var ctx = geometry.Open())
            {
                foreach (var mark in CaptureDocument.HighlighterMarks(points, gestureWidth))
                {
                    ctx.BeginFigure(new Point(mark.Left, mark.Top), true, true);
                    ctx.LineTo(new Point(mark.Right, mark.Top), false, false);
                    ctx.LineTo(new Point(mark.Right, mark.Bottom), false, false);
                    ctx.LineTo(new Point(mark.Left, mark.Bottom), false, false);
                }
            }
            Overlay.Children.Add(new PathShape
            {
                Data = geometry, Fill = new SolidColorBrush(Color.FromArgb(105, 255, 235, 0)),
                IsHitTestVisible = false
            });
        }
        else
        {
            var start = points[0];
            var dot = new Ellipse { Width = gestureWidth, Height = gestureWidth, Fill = brush, IsHitTestVisible = false };
            WpfCanvas.SetLeft(dot, start.X - gestureWidth / 2.0);
            WpfCanvas.SetTop(dot, start.Y - gestureWidth / 2.0);
            Overlay.Children.Add(dot);
            strokePreview = new Polyline
            {
                Stroke = brush, StrokeThickness = gestureWidth, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false
            };
            foreach (var p in points) strokePreview.Points.Add(new Point(p.X, p.Y));
            Overlay.Children.Add(strokePreview);
        }
    }

    private void AddBox(Rect bounds, Brush? fill, Brush stroke, double thickness)
    {
        var box = new RectangleShape
        {
            Width = bounds.Width, Height = bounds.Height, Fill = fill,
            Stroke = stroke, StrokeThickness = thickness, IsHitTestVisible = false
        };
        WpfCanvas.SetLeft(box, bounds.X);
        WpfCanvas.SetTop(box, bounds.Y);
        Overlay.Children.Add(box);
    }

    private static Rect ToRect(SKRect rect) => new(rect.Left, rect.Top, rect.Width, rect.Height);
    private static SolidColorBrush Ink(SKColor ink) => new(Color.FromArgb(ink.Alpha, ink.Red, ink.Green, ink.Blue));

    private void CancelCrop(object sender, RoutedEventArgs e) => PenTool.IsChecked = true;

    private void ApplyCrop(object sender, RoutedEventArgs e)
    {
        CancelGesture();
        if (cropArea is not Rect area) return;
        var pixels = new SKRectI((int)Math.Floor(area.Left), (int)Math.Floor(area.Top),
            (int)Math.Ceiling(area.Right), (int)Math.Ceiling(area.Bottom));
        if (pixels.Width != rendered.Width || pixels.Height != rendered.Height)
            document.ApplyCrop(pixels);
        PenTool.IsChecked = true;
        RefreshImage();
    }

    private void UndoClick(object sender, RoutedEventArgs e) => Revisit(redo: false);
    private void RedoClick(object sender, RoutedEventArgs e) => Revisit(redo: true);

    private void Revisit(bool redo)
    {
        CancelGesture();
        if (redo) document.Redo();
        else document.Undo();
        RefreshImage();
    }

    private async void SaveClick(object sender, RoutedEventArgs e) => await SaveAsync(chooseFolder: false);
    private async void SaveAsClick(object sender, RoutedEventArgs e) => await SaveAsync(chooseFolder: true);

    private async Task SaveAsync(bool chooseFolder)
    {
        if (saving) return;
        saving = true;
        SaveButton.IsEnabled = SaveAsButton.IsEnabled = false;
        try
        {
            var settings = getSettings();
            if (chooseFolder)
            {
                var picker = new Microsoft.Win32.OpenFolderDialog { Title = "저장 폴더 선택" };
                if (Directory.Exists(settings.SaveFolder)) picker.InitialDirectory = settings.SaveFolder;
                if (picker.ShowDialog(this) != true) return;
                settings = settings with { SaveFolder = picker.FolderName };
            }

            CancelGesture();
            DrawOverlay();
            Status.Text = "저장 중…";
            using var bitmap = CaptureDocument.Export(rendered);
            await Task.Run(() => CaptureOutput.Save(bitmap, settings, capturedAt));
            string? clipboardError = null;
            if (settings.AutoCopy)
            {
                try { CaptureOutput.Copy(bitmap); }
                catch (Exception ex) { clipboardError = ex.Message; }
            }
            if (!closed)
            {
                Close();
                if (clipboardError is not null)
                    System.Windows.MessageBox.Show($"파일은 저장했지만 클립보드 복사에 실패했습니다.\n{clipboardError}",
                        "Shotfy", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            if (!closed) Status.Text = $"저장 실패 · {ex.Message}";
        }
        finally
        {
            saving = false;
            if (!closed) SaveButton.IsEnabled = SaveAsButton.IsEnabled = true;
        }
    }

    private async void EditorKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        if (modifiers is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift))
        {
            bool shift = modifiers.HasFlag(ModifierKeys.Shift);
            if (e.Key == Key.S)
            {
                e.Handled = true;
                await SaveAsync(shift);
            }
            else if (e.Key == Key.Z || (!shift && e.Key == Key.Y))
            {
                e.Handled = true;
                Revisit(shift || e.Key == Key.Y);
            }
        }
        else if (e.Key == Key.Escape && (cropArea.HasValue || Overlay.IsMouseCaptured))
        {
            CancelGesture();
            PenTool.IsChecked = true;
            DrawOverlay();
            e.Handled = true;
        }
    }

    private void DragTitle(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void MinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
