using System.Text.RegularExpressions;
using System.Drawing.Imaging;
using System.Globalization;
using SkiaSharp;

namespace Shotfy;

internal static class CaptureOutput
{
    public static Bitmap ComposeWindow(Bitmap source, Color background, bool shadow)
    {
        int padding = shadow ? Math.Max(12, (int)Math.Round(source.Width * 0.025)) : 0;
        padding = Math.Min(padding, 38);
        var target = new Bitmap(source.Width + 2 * padding, source.Height + 2 * padding, PixelFormat.Format32bppPArgb);
        var targetData = target.LockBits(new Rectangle(Point.Empty, target.Size), ImageLockMode.WriteOnly, target.PixelFormat);
        try
        {
            using var surface = SKSurface.Create(Info(target), targetData.Scan0, targetData.Stride);
            surface.Canvas.Clear(new SKColor(background.R, background.G, background.B, background.A));

            var sourceData = source.LockBits(new Rectangle(Point.Empty, source.Size), ImageLockMode.ReadOnly, source.PixelFormat);
            try
            {
                using var image = SKImage.FromPixels(Info(source), sourceData.Scan0, sourceData.Stride);
                if (shadow)
                {
                    float blur = padding * 0.23f;
                    using var filter = SKImageFilter.CreateDropShadowOnly(0, padding * 0.17f, blur, blur, new SKColor(12, 18, 22, 104));
                    using var paint = new SKPaint { ImageFilter = filter };
                    surface.Canvas.DrawImage(image, padding, padding, paint);
                }
                surface.Canvas.DrawImage(image, padding, padding);
                surface.Canvas.Flush();
            }
            finally { source.UnlockBits(sourceData); }
        }
        finally { target.UnlockBits(targetData); }
        return target;
    }

    public static string GetFileName(string? pattern, ImageType format, DateTimeOffset capturedAt, int sequence = 0)
    {
        var culture = CultureInfo.InvariantCulture;
        pattern = string.IsNullOrWhiteSpace(pattern) ? "shotfy_Y%-M%-D%_h%-m%-s%_ss%" : pattern;
        string stem = Regex.Replace(pattern, "YY%|Y%|M%|D%|h%|m%|ss%|s%|n%|[uN]%", token => token.Value switch
        {
            "Y%" => capturedAt.ToString("yyyy", culture),
            "M%" => capturedAt.ToString("MM", culture),
            "D%" => capturedAt.ToString("dd", culture),
            "h%" => capturedAt.ToString("HH", culture),
            "m%" => capturedAt.ToString("mm", culture),
            "s%" => capturedAt.ToString("ss", culture),
            "ss%" => (capturedAt.Millisecond / 10).ToString("D2", culture),
            "n%" => sequence.ToString("D2", culture),
            "YY%" => capturedAt.ToString("yy", culture),
            "u%" or "N%" => capturedAt.ToUnixTimeSeconds().ToString(culture),
            _ => token.Value
        });

        if (stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || stem.EndsWith('.') || stem.EndsWith(' '))
            throw new FormatException("파일명에 사용할 수 없는 문자나 끝의 공백·마침표를 확인하세요.");

        if (Regex.IsMatch(stem, @"^(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³]) *(?:\.|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new FormatException("Windows에서 예약된 이름은 파일명으로 사용할 수 없습니다.");

        string name = stem + "." + format.ToString().ToLowerInvariant();
        if (name.Length > 255)
            throw new FormatException("확장자를 포함한 파일명이 255자를 넘습니다.");

        return name;
    }

    public static string Save(Bitmap bitmap, Settings settings, DateTimeOffset capturedAt)
    {
        string fileName = GetFileName(settings.FileNamePattern, settings.Format, capturedAt);
        string stem = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        bool useSequence = settings.FileNamePattern?.Contains("n%", StringComparison.Ordinal) == true;
        Directory.CreateDirectory(settings.SaveFolder);
        string temporary = Path.Combine(settings.SaveFolder, $".shotfy_{Guid.NewGuid():N}.tmp");
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                switch (settings.Format)
                {
                    case ImageType.Png:
                        bitmap.Save(output, ImageFormat.Png);
                        break;
                    case ImageType.Jpg:
                        using (var flat = Flatten(bitmap, settings.BackgroundColor))
                        using (var options = new EncoderParameters(1))
                        {
                            options.Param[0] = new EncoderParameter(Encoder.Quality, settings.Lossless ? 100L : (long)settings.Quality);
                            var codec = ImageCodecInfo.GetImageEncoders().First(codec => codec.FormatID == ImageFormat.Jpeg.Guid);
                            flat.Save(output, codec, options);
                        }
                        break;
                    case ImageType.WebP:
                        WriteWebP(bitmap, output, settings);
                        break;
                }
            }

            for (int suffix = 0; ; suffix++)
            {
                string name = suffix == 0 ? fileName : useSequence
                    ? GetFileName(settings.FileNamePattern, settings.Format, capturedAt, suffix)
                    : $"{stem}_{suffix.ToString("D2", CultureInfo.InvariantCulture)}{extension}";
                string path = Path.Combine(settings.SaveFolder, name);
                try { File.Move(temporary, path); return path; }
                catch (IOException) when (File.Exists(path)) { }
            }
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static void WriteWebP(Bitmap bitmap, Stream output, Settings settings)
    {
        var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, bitmap.PixelFormat);
        try
        {
            using var pixmap = new SKPixmap(Info(bitmap), data.Scan0, data.Stride);
            var options = settings.Lossless
                ? new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 75)
                : new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, settings.Quality);
            if (!pixmap.Encode(output, options))
                throw new IOException("WebP 이미지 인코딩에 실패했습니다.");
        }
        finally { bitmap.UnlockBits(data); }
    }

    private static SKImageInfo Info(Bitmap bitmap) => new(bitmap.Width, bitmap.Height, SKColorType.Bgra8888,
        bitmap.PixelFormat == PixelFormat.Format32bppRgb ? SKAlphaType.Opaque :
        bitmap.PixelFormat == PixelFormat.Format32bppPArgb ? SKAlphaType.Premul : SKAlphaType.Unpremul);

    private static Bitmap Flatten(Bitmap bitmap, Color background)
    {
        var result = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(result);
        graphics.Clear(background);
        graphics.DrawImageUnscaled(bitmap, 0, 0);
        return result;
    }

    public static void Copy(Bitmap bitmap)
    {
        using var png = new MemoryStream();
        bitmap.Save(png, ImageFormat.Png);
        png.Position = 0;
        var data = new DataObject();
        data.SetData("PNG", false, png);
        data.SetImage(bitmap);
        Clipboard.SetDataObject(data, copy: true, retryTimes: 6, retryDelay: 35);
    }
}
