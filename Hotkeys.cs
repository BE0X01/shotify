namespace Shotfy;

internal sealed class Hotkeys : NativeWindow, IDisposable
{
    private readonly Dictionary<Shortcut, int> registered = new();
    private readonly Dictionary<int, CaptureMode> modes = new();
    private int nextId = 1;
    public event Action<CaptureMode>? Pressed;

    public Hotkeys() => CreateHandle(new CreateParams { Parent = (nint)(-3) });

    public string[] Update(Settings settings, bool keepPreviousOnFailure)
    {
        var errors = new List<string>();
        var desired = new Dictionary<Shortcut, CaptureMode>();
        foreach (var (mode, shortcut) in settings.Shortcuts())
        {
            if (shortcut.Key == Keys.None) continue;
            if (!desired.TryAdd(shortcut, mode)) errors.Add($"{shortcut} 조합이 중복됩니다.");
        }

        var added = new List<Shortcut>();
        foreach (var shortcut in desired.Keys)
        {
            if (registered.ContainsKey(shortcut)) continue;
            int id = nextId++;
            if (Native.RegisterHotKey(Handle, id, shortcut.Modifiers | 0x4000, (uint)shortcut.Key))
            {
                registered.Add(shortcut, id);
                added.Add(shortcut);
            }
            else errors.Add($"{shortcut} 등록에 실패했습니다. Windows 또는 다른 앱에서 사용 중일 수 있습니다.");
        }

        if (keepPreviousOnFailure && errors.Count > 0)
        {
            foreach (var shortcut in added) Remove(shortcut);
            return errors.ToArray();
        }

        foreach (var shortcut in registered.Keys.Except(desired.Keys).ToArray()) Remove(shortcut);
        modes.Clear();
        foreach (var (shortcut, mode) in desired)
        {
            if (registered.TryGetValue(shortcut, out int id)) modes[id] = mode;
        }
        return errors.ToArray();
    }

    public void Suspend()
    {
        foreach (var shortcut in registered.Keys.ToArray()) Remove(shortcut);
        modes.Clear();
    }

    private void Remove(Shortcut shortcut)
    {
        if (registered.Remove(shortcut, out int id)) Native.UnregisterHotKey(Handle, id);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0312 && modes.TryGetValue((int)message.WParam, out var mode))
        {
            Pressed?.Invoke(mode);
            return;
        }
        base.WndProc(ref message);
    }

    public void Dispose()
    {
        foreach (var shortcut in registered.Keys.ToArray()) Remove(shortcut);
        DestroyHandle();
    }
}
