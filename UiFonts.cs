using System.Runtime.InteropServices;

namespace Shotfy;

internal static class UiFonts
{
    private static string family = "Segoe UI";

    public static void Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Pretendard-Regular.ttf");
        if (AddFontResourceEx(path, 0x10, 0) > 0) family = "Pretendard";
    }

    public static Font Regular { get; private set; } = SystemFonts.MessageBoxFont!;
    public static void Initialize() { Load(); Regular = Font(10); }
    public static Font Font(float size, bool bold = false) =>
        new(family, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceEx(string filename, uint flags, nint reserved);
}
