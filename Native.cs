using System.Text;
using System.Runtime.InteropServices;

namespace Shotfy;

internal static class Native
{
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] internal static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] internal static extern nint GetShellWindow();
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
        if (window == 0 || window == GetShellWindow() || !IsWindow(window)) return false;
        GetWindowThreadProcessId(window, out uint process);
        if (process == (uint)Environment.ProcessId) return false;
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString() is not ("Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" or "#32768");
    }
}
