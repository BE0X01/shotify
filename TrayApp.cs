using System.Diagnostics;

namespace Shotfy;

internal sealed class TrayApp : ApplicationContext
{
    private readonly Hotkeys hotkeys = new();
    private readonly NotifyIcon tray;
    private readonly Icon icon = new(Path.Combine(AppContext.BaseDirectory, "Assets", "shotfy.ico"));
    private readonly ContextMenuStrip menu = new();
    private readonly Native.WindowEvent foregroundChanged;
    private readonly nint foregroundHook;
    private readonly ToolStripMenuItem[] delayItems;
    private readonly System.Windows.Forms.Timer updateTimer = new() { Interval = 1000 };
    private readonly CancellationTokenSource updateLifetime = new();
    private readonly ToolStripMenuItem updateNotice = new("업데이트 있음") { Visible = false };
    private ReleaseInfo? latestRelease;
    private bool checkingUpdates;
    private string updateStatus = "확인 대기 중";
    private Settings settings;
    private SettingsWindow? preferences;
    private readonly HashSet<CaptureEditor> editors = new();
    private CancellationTokenSource? currentCapture;
    private nint lastTarget;
    private bool exiting;
    private string status = "";

    public TrayApp(bool startInTray)
    {
        try { settings = Settings.Load(); }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            settings = new Settings();
            status = "설정을 읽을 수 없어 기본 설정으로 시작했습니다.";
        }

        menu.Font = UiFonts.Small;
        menu.ForeColor = Color.FromArgb(20, 46, 59);
        menu.Renderer = new ToolStripProfessionalRenderer(new TrayColors());
        menu.ShowImageMargin = false;
        menu.Items.Add("전체화면 캡처", null, (_, _) => BeginCapture(CaptureMode.Screen, lastTarget));
        menu.Items.Add("활성 윈도우 캡처", null, (_, _) => BeginCapture(CaptureMode.Window, lastTarget));
        menu.Items.Add("영역 캡처", null, (_, _) => BeginCapture(CaptureMode.Region, lastTarget));
        var countdown = new ToolStripMenuItem("카운트다운");
        delayItems = new[] { 0, 3, 5, 10 }.Select(delay =>
        {
            var item = new ToolStripMenuItem(delay == 0 ? "즉시" : $"{delay}초") { Tag = delay };
            item.Click += (_, _) => ChangeDelay(delay);
            countdown.DropDownItems.Add(item);
            return item;
        }).ToArray();
        menu.Items.Add(countdown);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("저장 폴더 열기", null, (_, _) => OpenFolder());
        menu.Items.Add("환경설정", null, (_, _) => ShowSettings());
        updateNotice.Click += (_, _) =>
        {
            ShowSettings();
            preferences?.ShowGeneral();
        };
        menu.Items.Add(updateNotice);
        updateTimer.Tick += (_, _) =>
        {
            updateTimer.Interval = (int)TimeSpan.FromHours(12).TotalMilliseconds;
            _ = CheckUpdatesAsync();
        };
        updateTimer.Start();
        menu.Items.Add("종료", null, (_, _) => ExitThread());
        menu.Opening += (_, _) => UpdateDelayMenu();

        tray = new NotifyIcon { Icon = icon, Text = "shotfy", ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowSettings();
        };
        lastTarget = Native.ResolveCaptureTarget(Native.GetForegroundWindow(), 0);
        foregroundChanged = (_, _, window, _, _, _, _) =>
        {
            if (!menu.Visible && Native.IsCaptureTarget(window)) lastTarget = window;
        };
        const uint foregroundEvent = 0x0003;
        foregroundHook = Native.SetWinEventHook(foregroundEvent, foregroundEvent, 0, foregroundChanged, 0, 0, 0);

        hotkeys.Pressed += mode => BeginCapture(mode, Native.GetForegroundWindow());
        var errors = hotkeys.Update(settings, keepPreviousOnFailure: false);
        if (errors.Length > 0) status = string.Join(" ", errors.Prepend(status).Where(text => text.Length > 0));
        if (!startInTray) ShowSettings();
        else if (status.Length > 0) Notify(status, error: true);
    }

    private void UpdateDelayMenu()
    {
        foreach (var item in delayItems) item.Checked = (int)item.Tag! == settings.Delay;
    }

    private void ChangeDelay(int delay)
    {
        try
        {
            var updated = settings with { Delay = delay };
            updated.Save();
            settings = updated;
            preferences?.UpdateDelay(delay);
        }
        catch (Exception ex) { Notify(ex.Message, error: true); }
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(settings.SaveFolder);
            Process.Start(new ProcessStartInfo(settings.SaveFolder) { UseShellExecute = true });
        }
        catch (Exception ex) { Notify(ex.Message, error: true); }
    }

    private void ShowSettings()
    {
        if (preferences is null)
        {
            preferences = new SettingsWindow(settings, status, ApplySettings, EditingShortcut);
            preferences.UpdateRequested += () => _ = CheckUpdatesAsync();
            preferences.SetUpdateStatus(latestRelease, updateStatus, checkingUpdates);
            preferences.Closed += (_, _) =>
            {
                preferences = null;
                if (!exiting) ExitThread();
            };
        }
        if (!preferences.IsVisible) preferences.Show();
        preferences.Activate();
    }

    private async Task CheckUpdatesAsync()
    {
        if (checkingUpdates || updateLifetime.IsCancellationRequested) return;
        var token = updateLifetime.Token;
        checkingUpdates = true;
        preferences?.SetUpdateStatus(latestRelease, "확인 중…", true);
        try
        {
            latestRelease = await ReleaseUpdates.FetchAsync(token);
            updateStatus = latestRelease is null ? "공개 릴리즈 없음" :
                latestRelease.Version > ReleaseUpdates.Current
                    ? latestRelease.Installer is null ? "업데이트 있음 · 설치 파일 등록 대기 중" : "업데이트 있음"
                    : "최신 버전입니다";
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException
            or FormatException or InvalidOperationException or KeyNotFoundException)
        {
            if (token.IsCancellationRequested) return;
            updateStatus = "업데이트를 확인할 수 없습니다";
        }
        finally
        {
            checkingUpdates = false;
            if (!token.IsCancellationRequested)
            {
                updateNotice.Visible = latestRelease?.Version > ReleaseUpdates.Current;
                preferences?.SetUpdateStatus(latestRelease, updateStatus, false);
            }
        }
    }

    private void EditingShortcut(bool editing)
    {
        if (editing) hotkeys.Suspend();
        else hotkeys.Update(settings, keepPreviousOnFailure: false);
    }

    private string? ApplySettings(Settings updated, bool startWithWindows)
    {
        var previous = settings;
        var errors = hotkeys.Update(updated, keepPreviousOnFailure: true);
        if (errors.Length > 0) return string.Join(" ", errors);
        bool startupChanged = false;
        bool oldStartup = false;
        try
        {
            oldStartup = Settings.StartsWithWindows();
            if (oldStartup != startWithWindows)
            {
                Settings.SetStartup(startWithWindows);
                startupChanged = true;
            }
            updated.Save();
            settings = updated;
            status = "";
            return null;
        }
        catch (Exception ex)
        {
            hotkeys.Update(previous, keepPreviousOnFailure: false);
            if (startupChanged)
            {
                try { Settings.SetStartup(oldStartup); }
                catch (Exception rollback) { return $"{ex.Message} 자동 시작 복구 실패 · {rollback.Message}"; }
            }
            return ex.Message;
        }
    }

    private async void BeginCapture(CaptureMode mode, nint foreground)
    {
        if (currentCapture is not null) return;
        using var cancellation = new CancellationTokenSource();
        currentCapture = cancellation;
        try
        {
            Settings snapshot = settings;
            if (!snapshot.AutoSave && !snapshot.AutoCopy && !snapshot.OpenEditorAfterCapture)
            {
                Notify("환경설정에서 자동 저장 또는 클립보드 복사를 켜세요.", error: true);
                return;
            }

            nint window = mode == CaptureMode.Window ? Native.ResolveCaptureTarget(foreground, lastTarget) : 0;
            await Task.Yield();
            if (snapshot.Delay > 0 && !await Countdown.RunAsync(snapshot.Delay, cancellation.Token)) return;

            cancellation.Token.ThrowIfCancellationRequested();
            if (mode == CaptureMode.Window && !Native.IsCaptureTarget(window))
                window = Native.ResolveCaptureTarget(Native.GetForegroundWindow(), lastTarget);
            using Bitmap? bitmap = await CaptureAsync(mode, window, snapshot, cancellation.Token);
            if (bitmap is null) return;
            var capturedAt = DateTimeOffset.Now;
            cancellation.Token.ThrowIfCancellationRequested();

            if (snapshot.PlaysSound(mode)) Native.PlayShutter();

            if (snapshot.OpenEditorAfterCapture)
            {
                var editor = new CaptureEditor(bitmap, capturedAt, () => settings);
                editors.Add(editor);
                editor.Closed += (_, _) => editors.Remove(editor);
                try { editor.Show(); }
                catch
                {
                    editors.Remove(editor);
                    editor.Close();
                    throw;
                }
                editor.Activate();
                return;
            }

            var errors = new List<string>();
            if (snapshot.AutoCopy)
            {
                try { CaptureOutput.Copy(bitmap); }
                catch (Exception ex) { errors.Add("클립보드 · " + ex.Message); }
            }

            string? path = null;
            if (snapshot.AutoSave)
            {
                try { path = await Task.Run(() => CaptureOutput.Save(bitmap, snapshot, capturedAt), cancellation.Token); }
                catch (Exception ex) when (ex is not OperationCanceledException) { errors.Add("저장 · " + ex.Message); }
            }

            if (errors.Count > 0) Notify(string.Join(Environment.NewLine, errors), error: true);
            else if (snapshot.Notify) Notify(path is null ? "클립보드에 복사했습니다." : Path.GetFileName(path), error: false);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Notify(ex.Message, error: true); }
        finally { currentCapture = null; }
    }

    private static async Task<Bitmap?> CaptureAsync(CaptureMode mode, nint window, Settings settings, CancellationToken token)
    {
        if (mode == CaptureMode.Window)
        {
            if (!Native.IsCaptureTarget(window))
                throw new InvalidOperationException("캡처할 수 있는 창이 없습니다.");
            using var raw = await WindowCapture.CaptureAsync(window, token);
            Color background = settings.SolidBackground ? settings.BackgroundColor : Color.Transparent;
            return CaptureOutput.ComposeWindow(raw, background, settings.EffectiveShadow);
        }

        Native.DwmFlush();
        if (mode == CaptureMode.Screen) return DesktopCapture.CaptureCursorMonitor();

        var bounds = SystemInformation.VirtualScreen;

        using var desktop = DesktopCapture.Capture(bounds);
        using var overlay = new RegionOverlay(desktop, bounds, settings.DimRegionBackground);
        return overlay.ShowDialog() == DialogResult.OK
            ? desktop.Clone(overlay.Selection, desktop.PixelFormat) : null;
    }

    private void Notify(string message, bool error)
    {
        if (!CaptureNotifications.TryShow(message, error))
            tray.ShowBalloonTip(3500, "Shotfy", message, error ? ToolTipIcon.Warning : ToolTipIcon.None);
    }

    protected override void ExitThreadCore()
    {
        if (exiting) return;
        exiting = true;
        currentCapture?.Cancel();
        if (foregroundHook != 0) Native.UnhookWinEvent(foregroundHook);
        GC.KeepAlive(foregroundChanged);
        updateTimer.Dispose();
        updateLifetime.Cancel();
        updateLifetime.Dispose();
        preferences?.CloseForExit();
        foreach (var editor in editors.ToArray()) editor.Close();
        tray.Visible = false;
        tray.Dispose();
        icon.Dispose();
        menu.Dispose();
        hotkeys.Dispose();
        base.ExitThreadCore();
    }
}

internal sealed class TrayColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Color.FromArgb(252, 254, 255);
    public override Color MenuBorder => Color.FromArgb(198, 219, 228);
    public override Color MenuItemSelected => Color.FromArgb(225, 242, 248);
    public override Color MenuItemBorder => MenuItemSelected;
}

internal sealed class Countdown : Form
{
    private readonly Label display;

    private Countdown()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        ClientSize = new Size(180, 82);
        BackColor = Color.FromArgb(12, 61, 83);
        ForeColor = Color.White;
        var work = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(work.Left + (work.Width - Width) / 2, work.Top + 44);
        display = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = UiFonts.Regular, UseCompatibleTextRendering = true };
        Controls.Add(display);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x08000000;
            return parameters;
        }
    }

    public static async Task<bool> RunAsync(int seconds, CancellationToken token)
    {
        using var overlay = new Countdown();
        var watch = Stopwatch.StartNew();
        overlay.display.Text = $"{seconds}초  ·  Esc";
        overlay.Show();
        while (watch.Elapsed.TotalSeconds < seconds)
        {
            if ((Native.GetAsyncKeyState((int)Keys.Escape) & 0x8000) != 0) return false;
            int left = (int)Math.Ceiling(seconds - watch.Elapsed.TotalSeconds);
            overlay.display.Text = $"{left}초  ·  Esc";
            await Task.Delay(20, token);
        }
        overlay.Close();
        return true;
    }
}
