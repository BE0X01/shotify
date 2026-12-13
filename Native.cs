using System.Text;
using System.Runtime.InteropServices;

namespace Shotfy;

internal static class Native
{
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] internal static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(nint window, int index);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, nint parameter);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
    [DllImport("user32.dll")] internal static extern nint SetWinEventHook(uint first, uint last, nint module,
        WindowEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(nint hook);

    private delegate bool EnumWindow(nint window, nint parameter);
    internal delegate void WindowEvent(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder name, int maxLength);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)] internal static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("dwmapi.dll")] internal static extern int DwmFlush();

    [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
    [DllImport("user32.dll")] internal static extern nint SendMessage(nint window, uint message, nint wparam, nint lparam);

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW")]
    private static extern bool PlaySound(nint sound, nint module, uint flags);

    private static readonly Lazy<byte[]> Shutter = new(() =>
    {
        using var stream = typeof(Native).Assembly.GetManifestResourceStream("shotfy.shutter.wav")!;
        var bytes = GC.AllocateUninitializedArray<byte>(checked((int)stream.Length), pinned: true);
        stream.ReadExactly(bytes);
        return bytes;
    });

    internal static unsafe bool PlayShutter()
    {
        const uint asyncMemoryNoDefault = 0x0007;
        fixed (byte* sound = Shutter.Value)
            return PlaySound((nint)sound, 0, asyncMemoryNoDefault);
    }

    internal static bool IsCaptureTarget(nint window)
    {
        if (window == 0 || window == GetShellWindow() || !IsWindow(window) ||
            !IsWindowVisible(window) || IsIconic(window)) return false;

        const int toolWindow = 0x80, noActivate = 0x08000000, appWindow = 0x40000;
        int style = GetWindowLong(window, -20);
        if ((style & (toolWindow | noActivate)) != 0 && (style & appWindow) == 0) return false;
        if (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return false;

        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString() is not ("Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" or "#32768");
    }

    internal static nint ResolveCaptureTarget(nint foreground, nint previous)
    {
        if (IsCaptureTarget(foreground)) return foreground;
        if (IsCaptureTarget(previous)) return previous;

        nint result = 0;
        EnumWindows((window, _) =>
        {
            if (!IsCaptureTarget(window)) return true;
            result = window;
            return false;
        }, 0);
        return result;
    }
}
