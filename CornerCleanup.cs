using System.Runtime.InteropServices;

namespace Shotfy;

internal static class CornerCleanup
{
    public static void RemoveShadow(nint window, byte[] pixels, int stride, int width, int height)
    {
        const int extendedStyle = -20;
        const int layeredWindow = 0x00080000;
        if ((GetWindowLong(window, extendedStyle) & layeredWindow) != 0) return;

        nint region = CreateRectRgn(0, 0, 0, 0);
        if (region == 0) return;
        try
        {
            // Explicitly shaped windows supply their own silhouette.
            if (GetWindowRgn(window, region) != 0) return;
        }
        finally { DeleteObject(region); }

        uint dpi = GetDpiForWindow(window);
        RemoveShadow(pixels, stride, width, height, dpi == 0 ? 96 : dpi);
    }

    internal static void RemoveShadow(byte[] pixels, int stride, int width, int height, uint dpi)
    {
        int size = Math.Min(Math.Clamp((int)Math.Ceiling(16 * dpi / 96.0), 16, 48), Math.Min(width, height) / 2);
        if (size < 2) return;

        CleanCorner(pixels, stride, width, height, size, 0, 0, 1, 1);
        CleanCorner(pixels, stride, width, height, size, width - 1, 0, -1, 1);
        CleanCorner(pixels, stride, width, height, size, 0, height - 1, 1, -1);
        CleanCorner(pixels, stride, width, height, size, width - 1, height - 1, -1, -1);
    }

    private static void CleanCorner(byte[] pixels, int stride, int width, int height,
        int size, int originX, int originY, int stepX, int stepY)
    {
        int origin = originY * stride + originX * 4;
        int outsideAlpha = pixels[origin + 3];
        if (outsideAlpha == 0 || outsideAlpha > 72 || !IsNearBlack(pixels, origin)) return;

        // Start at the outer corner and follow the faint shadow connected to it.
        int shadowCeiling = Math.Clamp(outsideAlpha + 24, 44, 96);
        Span<bool> visited = stackalloc bool[size * size];
        visited.Clear();
        Span<int> pending = stackalloc int[size * size];
        Span<int> delta = [-1, 0, 1, 0, -1];
        int count = 1;
        pending[0] = 0;
        visited[0] = true;

        while (count > 0)
        {
            int cell = pending[--count];
            int u = cell % size, v = cell / size;
            int x = originX + stepX * u, y = originY + stepY * v;
            int index = y * stride + x * 4;
            if (pixels[index + 3] > shadowCeiling || !IsNearBlack(pixels, index)) continue;

            // Keep weak anti-aliasing pixels next to the contour revealed by the capture.
            if (TouchesWindow(pixels, stride, width, height, x, y)) continue;
            pixels.AsSpan(index, 4).Clear();

            for (int direction = 0; direction < 4; direction++)
            {
                int nextU = u + delta[direction];
                int nextV = v + delta[direction + 1];
                if ((uint)nextU >= size || (uint)nextV >= size) continue;
                int neighbor = nextV * size + nextU;
                if (visited[neighbor]) continue;
                visited[neighbor] = true;
                pending[count++] = neighbor;
            }
        }
    }

    private static bool IsNearBlack(byte[] pixels, int index)
    {
        // The capture uses premultiplied BGRA, so the RGB bound scales with alpha.
        int limit = Math.Max(2, pixels[index + 3] * 36 / 255);
        return pixels[index] <= limit && pixels[index + 1] <= limit && pixels[index + 2] <= limit;
    }

    private static bool TouchesWindow(byte[] pixels, int stride, int width, int height, int x, int y)
    {
        for (int row = Math.Max(0, y - 1); row <= Math.Min(height - 1, y + 1); row++)
        for (int column = Math.Max(0, x - 1); column <= Math.Min(width - 1, x + 1); column++)
            if (pixels[row * stride + column * 4 + 3] >= 128) return true;
        return false;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll")]
    private static extern int GetWindowRgn(nint window, nint region);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("gdi32.dll")]
    private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint handle);
}
