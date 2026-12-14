using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Shotfy;

internal static class Probe
{
    public static void Run(string directory)
    {
        Directory.CreateDirectory(directory);
        using var sample = new Form
        {
            Text = "shotfy · 캡처 검증",
            ClientSize = new Size(400, 240),
            BackColor = Color.FromArgb(26, 26, 30),
            StartPosition = FormStartPosition.CenterScreen
        };
        var report = new List<string>();
        SettingsWindow? ui = null;
        sample.Shown += async (_, _) =>
        {
            try
            {
                await Task.Delay(420);
                Require(Native.IsCaptureTarget(sample.Handle), "visible application window is eligible for foreground capture");
                Require(Native.ResolveCaptureTarget(0, sample.Handle) == sample.Handle, "visible previous window used when the shell has focus");
                using (var hidden = new Form())
                {
                    Require(!Native.IsCaptureTarget(hidden.Handle), "hidden window cannot replace a valid capture target");
                    Require(Native.ResolveCaptureTarget(hidden.Handle, sample.Handle) == sample.Handle,
                        "invalid foreground falls back to the last valid window");
                }
                report.Add("visible foreground and shell/hidden-window fallbacks verified");
                using var raw = await WindowCapture.CaptureAsync(sample.Handle, CancellationToken.None);
                var borderless = await WindowCapture.GetBorderlessAccessAsync();
                report.Add($"Windows borderless access: {borderless?.ToString() ?? "unavailable"}");
                report.Add($"native window {raw.Size}, corner alpha {raw.GetPixel(0, 0).A}, center alpha {raw.GetPixel(raw.Width / 2, raw.Height / 2).A}");
                var cornerAlpha = new[]
                {
                    raw.GetPixel(0, 0).A, raw.GetPixel(raw.Width - 1, 0).A,
                    raw.GetPixel(0, raw.Height - 1).A, raw.GetPixel(raw.Width - 1, raw.Height - 1).A
                };
                Require(cornerAlpha.All(alpha => alpha == 0), $"native outside corner alpha: {string.Join(", ", cornerAlpha)}");
                Require(raw.GetPixel(raw.Width / 2, raw.Height / 2).A == 255, "native window interior opaque");
                Require(Enumerable.Range(0, 12).Any(y => Enumerable.Range(0, 12)
                    .Any(x => raw.GetPixel(x, y).A is > 0 and < 255)), "native rounded contour keeps soft edges");
                report.Add($"outside corner alpha: {string.Join(", ", cornerAlpha)}");
                using var cornerOnBlue = CaptureOutput.ComposeWindow(raw, Color.FromArgb(0, 81, 224), false);
                cornerOnBlue.Save(Path.Combine(directory, "window-corner-blue.png"), ImageFormat.Png);
                TestCornerCleanup(report);
                if (raw.GetPixel(0, 0).A == 0 || raw.GetPixel(0, 0).A < raw.GetPixel(raw.Width / 2, raw.Height / 2).A)
                    raw.Save(Path.Combine(directory, "window-native.png"), ImageFormat.Png);

                using var shape = new GraphicsPath();
                shape.AddPolygon([new Point(0, 0), new Point(250, 0), new Point(250, 80),
                    new Point(390, 80), new Point(390, 245), new Point(0, 245)]);
                sample.Region = new Region(shape);
                await Task.Delay(240);
                using var cutout = await WindowCapture.CaptureAsync(sample.Handle, CancellationToken.None);
                byte cutoutAlpha = cutout.GetPixel(cutout.Width - 20, 30).A;
                byte insideAlpha = cutout.GetPixel(25, 100).A;
                report.Add($"irregular window {cutout.Size}, cutout alpha {cutoutAlpha}, interior alpha {insideAlpha}");
                Require(cutoutAlpha == 0 && insideAlpha == 255, "irregular window silhouette");
                cutout.Save(Path.Combine(directory, "window-cutout.png"), ImageFormat.Png);

                using var transparent = CaptureOutput.ComposeWindow(cutout, Color.Transparent, false);
                using var solid = CaptureOutput.ComposeWindow(cutout, Color.Orange, false);
                using var shadow = CaptureOutput.ComposeWindow(cutout, Color.Transparent, true);
                using var solidShadow = CaptureOutput.ComposeWindow(cutout, Color.Orange, true);
                Require(transparent.GetPixel(cutout.Width - 20, 30).A == 0, "transparent background");
                Require(solid.GetPixel(cutout.Width - 20, 30).ToArgb() == Color.Orange.ToArgb(), "solid background");
                int pad = (shadow.Width - cutout.Width) / 2;
                Require(shadow.GetPixel(pad - 2, shadow.Height / 2).A is > 0 and < 255, "shadow outside source");
                Require(solidShadow.GetPixel(pad - 2, shadow.Height / 2).A == 255, "shadow on solid background");
                shadow.Save(Path.Combine(directory, "shadow.png"), ImageFormat.Png);
                report.Add("transparent and solid backgrounds and independent shadow verified");

                var settings = new Settings { SaveFolder = directory, Background = "#FFA500" };
                foreach (var (format, lossless) in new[] { (ImageType.Png, true), (ImageType.Jpg, false), (ImageType.WebP, true), (ImageType.WebP, false) })
                {
                    var path = CaptureOutput.Save(transparent, settings with { Format = format, Lossless = lossless, Quality = 76 }, DateTimeOffset.Now);
                    report.Add($"encode {format} lossless={lossless}: {Path.GetFileName(path)} ({new FileInfo(path).Length} bytes)");
                }

                TestFileName(transparent, directory, report);
                using var screen = DesktopCapture.Capture(SystemInformation.VirtualScreen);
                Require(screen.Size == SystemInformation.VirtualScreen.Size, "virtual desktop dimensions");
                report.Add($"desktop capture {screen.Size}, monitors={Screen.AllScreens.Length}, DPI={sample.DeviceDpi}");

                TestRegion(screen, report);
                TestCursorMonitor(report);
                TestRegionCancel(true, Color.White, report);
                TestRegionCancel(false, Color.Black, report);
                TestRegionCancel(false, Color.FromArgb(118, 118, 118), report);

                using var hotkeys = new Hotkeys();
                using var competitor = new Hotkeys();
                var disabled = new Settings { ScreenKey = default, WindowKey = default, RegionKey = default };
                var selected = disabled with { ScreenKey = new Shortcut(6, Keys.F10) };
                Require(hotkeys.Update(selected, true).Length == 0, "register shortcut");
                Require(competitor.Update(selected, true).Length == 1, "detect global conflict");
                Require(hotkeys.Update(selected with { RegionKey = selected.ScreenKey }, true).Length == 1, "detect duplicate");
                Require(competitor.Update(selected, true).Length == 1, "preserve earlier shortcut on conflict");
                report.Add("shortcut registration, cross-window conflict and rollback verified");

                Settings? applied = null;
                ui = new SettingsWindow(settings with { Format = ImageType.Jpg, Lossless = false }, "", (updated, _) => { applied = updated; return null; }, _ => { });
                ui.Show();
                await Task.Delay(150);
                var handle = new System.Windows.Interop.WindowInteropHelper(ui).Handle;
                Require(ui.ActualWidth == 520, "WPF settings window is 520 DIPs wide");
                Require(ui.FontSize == 12 && ui.UseLayoutRounding, "compact and DPI-aligned WPF typography");
                Require(ui.FontFamily.Source == "Malgun Gothic", "settings font is Malgun Gothic");
                await Snapshot("preferences.png");

                Click(ui.WindowTab);
                Require(ui.PreviewBackground.Background is System.Windows.Media.DrawingBrush checker &&
                    checker.TileMode == System.Windows.Media.TileMode.Tile, "transparency preview uses vector checkerboard tiles");
                await Snapshot("preferences-window.png");
                ui.Shadow.IsChecked = true;
                ui.SolidBackground.IsChecked = true;
                Require(!ui.Shadow.IsEnabled && ui.PreviewCard.Effect is null && ui.ColorButton.IsEnabled,
                    "solid color disables the shadow in the UI and preview");
                Click(ui.SaveButton);
                Require(applied is { SolidBackground: true, EffectiveShadow: false }, "solid capture ignores shadow");
                ui.TransparentBackground.IsChecked = true;
                Require(ui.Shadow.IsEnabled && ui.PreviewCard.Effect is not null, "transparent mode restores preview shadow");

                Click(ui.CaptureTab);
                await Task.Delay(120);
                ui.DelayBox.ApplyTemplate();
                ui.DelayBox.Focus();
                ui.DelayBox.IsDropDownOpen = true;
                await Task.Delay(120);
                Require(ui.DelayBox.Template.FindName("PART_Popup", ui.DelayBox) is System.Windows.Controls.Primitives.Popup { IsOpen: true },
                    "restyled dropdown opens");
                ui.DelayBox.IsDropDownOpen = false;
                await Snapshot("preferences-capture.png");
                Require(ui.DimRegion.IsChecked == true, "existing dim behavior is the default");
                ui.DimRegion.IsChecked = false;
                ui.ScreenSound.IsChecked = false;
                ui.WindowSound.IsChecked = true;
                ui.RegionSound.IsChecked = true;
                Click(ui.SaveButton);
                Require(applied?.DimRegionBackground == false, "dim preference passed through settings");
                Require(applied != null && !applied.PlaysSound(CaptureMode.Screen) &&
                    applied.PlaysSound(CaptureMode.Window) && applied.PlaysSound(CaptureMode.Region),
                    "capture sound settings are independent");

                bool checkedManually = false;
                ui.UpdateRequested += () => checkedManually = true;
                Click(ui.GeneralTab);
                using var releaseJson = System.Text.Json.JsonDocument.Parse("""
                    {"tag_name":"v1.0.4","assets":[
                        {"name":"shotfy-setup-1.0.4-win-x64.exe","browser_download_url":"https://invalid.example/shotfy.exe"},
                        {"name":"shotfy-setup-1.0.4-win-x64.exe","browser_download_url":"https://github.com/BE0X01/shotify/releases/download/v1.0.4/shotfy-setup-1.0.4-win-x64.exe"}]}
                    """);
                var latest = ReleaseUpdates.ParseRelease(releaseJson.RootElement);
                Require(latest.Version > ReleaseUpdates.Current && latest.Installer?.Host == "github.com",
                    "release installer follows only the GitHub project asset");
                ui.SetUpdateStatus(latest, "업데이트 있음", false);
                Require(ui.DownloadButton.IsVisible && ui.UpdateVersions.Text.Contains("1.0.4"), "new EXE download is visible");
                Click(ui.CheckUpdateButton);
                Require(checkedManually, "manual update check");
                await Snapshot("preferences-update.png");

                Click(ui.StorageTab);
                ui.FileNamePattern.Text = "invalid/name";
                Click(ui.SaveButton);
                Require(applied?.FileNamePattern == null, "invalid filename rule cannot be saved");
                ui.FileNamePattern.Text = "shot_Y%-M%-D%_h%-m%-s%_n%";
                Require(ui.FileNameExample.Text.Contains("shot_") && ui.FileNameExample.Text.EndsWith(".jpg") &&
                    !ui.FileNameExample.Text.Contains('%'), "filename preview displays the expanded name");
                Require(ui.Quality.IsEnabled, "JPG enables the quality slider");
                ui.Quality.Value = 72;
                Click(ui.SaveButton);
                Require(applied?.Quality == 72 && applied.FileNamePattern == ui.FileNamePattern.Text, "quality and filename rule saved");
                ui.Lossless.IsChecked = true;
                Require(!ui.Quality.IsEnabled && ui.QualityValue.Text == "100%", "JPG lossless option uses effective quality 100");
                ui.WebPFormat.IsChecked = true;
                ui.Lossless.IsChecked = true;
                Require(!ui.Quality.IsEnabled && ui.Quality.Foreground is System.Windows.Media.SolidColorBrush brush &&
                    brush.Color == System.Windows.Media.Color.FromRgb(197, 203, 208), "lossless slider is light gray and disabled");
                await Snapshot("preferences-storage.png");

                ui.PngFormat.IsChecked = true;
                ui.Lossless.IsChecked = false;
                Require(!ui.Quality.IsEnabled && ui.QualityValue.Text == "—", "PNG always disables lossy quality");
                ui.WebPFormat.IsChecked = true;
                Require(ui.Quality.IsEnabled && ui.QualityValue.Text == "72%", "unchecking lossless restores saved slider value");
                ui.Lossless.IsChecked = true;

                var scaled = new System.Windows.Media.Imaging.RenderTargetBitmap(650, 518, 120, 120,
                    System.Windows.Media.PixelFormats.Pbgra32);
                scaled.Render((System.Windows.Media.Visual)ui.Content);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(scaled));
                using (var image = File.Create(Path.Combine(directory, "preferences-125dpi.png"))) encoder.Save(image);

                Click(ui.ShortcutsTab);
                var presentation = System.Windows.PresentationSource.FromVisual(ui)!;
                var key = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                    presentation, Environment.TickCount, System.Windows.Input.Key.F8)
                {
                    RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent
                };
                ui.ScreenKey.RaiseEvent(key);
                Click(ui.SaveButton);
                Require(applied?.ScreenKey.Key == Keys.F8, "WPF keyboard capture persists shortcut");
                Require(ui.Feedback.Text == "설정을 저장했습니다.", "save confirmation is immediately visible");
                await Task.Delay(2150);
                Require(ui.Feedback.Text == "", "save confirmation expires after two seconds");
                foreach (var button in new[] { ui.MinimizeButton, ui.CloseButton })
                {
                    Require(button.ActualWidth == 37 && button.ActualHeight >= 28, "compact icon has a separate window-button hit target");
                    Click(button);
                    Require(!ui.IsVisible, "window button hides preferences");
                    ui.Show();
                    Require(ui.IsVisible, "preferences reopen after hiding");
                }
                bool closed = false;
                ui.Closed += (_, _) => closed = true;
                ui.HideToTray.IsChecked = false;
                Click(ui.SaveButton);
                Require(applied?.HideToTrayOnClose == false, "close-to-tray option is saved");
                Click(ui.MinimizeButton);
                Require(!ui.IsVisible && !closed, "minimize always hides");
                ui.Show();
                Click(ui.CloseButton);
                Require(closed, "close exits with the tray option off");
                ui = null;
                TestSettingsAndEncoding(transparent, settings, directory);
                var toast = CaptureNotifications.CreateContent("A & B.png", false);
                Require(toast.GetElementsByTagName("image")[0].InnerText == "" &&
                    ((Windows.Data.Xml.Dom.XmlElement)toast.GetElementsByTagName("image")[0]).GetAttribute("src").EndsWith("/Assets/shotfy.png") &&
                    toast.GetElementsByTagName("text")[1].InnerText == "A & B.png", "toast uses the current icon and preserves text");
                report.Add("radio groups, opacity-aware shadow, lossless encoding, tray close behavior, toast icon and transient save feedback verified");

                async Task Snapshot(string name)
                {
                    await Task.Delay(140);
                    using var screenshot = await WindowCapture.CaptureAsync(handle, CancellationToken.None);
                    screenshot.Save(Path.Combine(directory, name), ImageFormat.Png);
                }

                static void Click(System.Windows.Controls.Button button) =>
                    button.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

                report.Add(Native.PlayShutter() ? "Windows accepted shutter WAV playback" : "Windows could not play the shutter WAV");
                report.Add("PASS");
            }
            catch (Exception ex)
            {
                report.Add(ex.ToString());
                Environment.ExitCode = 1;
            }
            finally
            {
                File.WriteAllLines(Path.Combine(directory, "report.txt"), report);
                ui?.CloseForExit();
                sample.Close();
            }
        };
        Application.Run(sample);
    }

    private static void TestFileName(Bitmap screenshot, string directory, List<string> report)
    {
        var time = new DateTimeOffset(2026, 1, 2, 3, 4, 5, 678, TimeSpan.FromHours(9));
        const string pattern = "캡처_Y%-M%-D%_h%-m%-s%_n%";
        string name = CaptureOutput.GetFileName(pattern, ImageType.Png, time);
        Require(name == "캡처_2026-01-02_03-04-05_67.png", $"all filename tokens: {name}");
        Require(CaptureOutput.GetFileName(null, ImageType.Jpg, time) == "shotfy_2026-01-02_03-04-05_67.jpg",
            "legacy automatic filename");
        foreach (string invalid in new[] { "parent/shot", "CON.YYYY%", "shot." })
        {
            try
            {
                CaptureOutput.GetFileName(invalid, ImageType.Png, time);
                throw new InvalidOperationException($"Invalid filename accepted: {invalid}");
            }
            catch (FormatException) { }
        }

        string target = Path.Combine(directory, "filename-" + Guid.NewGuid().ToString("N"));
        var settings = new Settings { SaveFolder = target, FileNamePattern = pattern };
        string first = CaptureOutput.Save(screenshot, settings, time);
        string second = CaptureOutput.Save(screenshot, settings, time);
        Require(File.Exists(first) && Path.GetFileName(first) == name, "save to the expanded filename");
        Require(File.Exists(second) && Path.GetFileName(second) == Path.GetFileNameWithoutExtension(name) + "_01.png",
            "duplicate filename suffix");
        report.Add($"filename tokens, validation, default and duplicate suffix verified: {name}");
    }

    private static void TestRegion(Bitmap desktop, List<string> report)
    {
        var bounds = SystemInformation.VirtualScreen;
        Point start = Screen.PrimaryScreen!.Bounds.Location + new Size(100, 100);
        Point end = Screen.AllScreens.FirstOrDefault(screen => !screen.Primary)?.Bounds.Location + new Size(220, 190)
            ?? start + new Size(220, 190);
        Point oldCursor = Cursor.Position;
        using var overlay = new RegionOverlay(desktop, bounds, dimBackground: true);
        using var timer = new System.Windows.Forms.Timer { Interval = 140 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Cursor.Position = start;
            Native.SendMessage(overlay.Handle, 0x0201, 1, 0);
            Cursor.Position = end;
            Native.SendMessage(overlay.Handle, 0x0200, 1, 0);
            Native.SendMessage(overlay.Handle, 0x0202, 0, 0);
        };
        try
        {
            timer.Start();
            Require(overlay.ShowDialog() == DialogResult.OK, "region confirmed");
            var actual = overlay.Selection;
            Require(actual.Location == new Point(Math.Min(start.X, end.X) - bounds.Left, Math.Min(start.Y, end.Y) - bounds.Top) &&
                actual.Size == new Size(Math.Abs(start.X - end.X), Math.Abs(start.Y - end.Y)), "physical region coordinates");
            using var cropped = desktop.Clone(actual, desktop.PixelFormat);
            Require(cropped.Size == actual.Size, "region bitmap");
            report.Add($"region drag verified {actual}, monitors={Screen.AllScreens.Length}");
        }
        finally { Cursor.Position = oldCursor; }
    }

    private static void TestCursorMonitor(List<string> report)
    {
        Point oldCursor = Cursor.Position;
        try
        {
            foreach (var screen in Screen.AllScreens)
            {
                var bounds = screen.Bounds;
                Cursor.Position = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
                using var capture = DesktopCapture.CaptureCursorMonitor();
                Require(capture.Size == bounds.Size, "fullscreen captures the monitor under the cursor");
                report.Add($"cursor monitor {screen.DeviceName}: {capture.Width}x{capture.Height}");
            }
        }
        finally { Cursor.Position = oldCursor; }
    }

    private static void TestRegionCancel(bool dim, Color scene, List<string> report)
    {
        var bounds = Screen.PrimaryScreen!.Bounds;
        var oldCursor = Cursor.Position;
        using var desktop = new Bitmap(bounds.Width, bounds.Height);
        using (var graphics = Graphics.FromImage(desktop)) graphics.Clear(scene);

        using var overlay = new RegionOverlay(desktop, bounds, dim);
        using var timer = new System.Windows.Forms.Timer { Interval = 140 };
        using var sample = new Bitmap(overlay.Width, overlay.Height);
        int background = 0;
        bool onePixel = false;
        bool dashLengthsCorrect = false;
        bool noSizeLabel = false;
        bool canceledByRightClick = false;

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Cursor.Position = bounds.Location + new Size(100, 100);
            Native.SendMessage(overlay.Handle, 0x0201, 1, 0);
            Cursor.Position += new Size(240, 200);
            Native.SendMessage(overlay.Handle, 0x0200, 1, 0);
            overlay.DrawToBitmap(sample, new Rectangle(Point.Empty, sample.Size));
            background = sample.GetPixel(20, 20).R;
            var runs = Enumerable.Range(110, 220).Select(x => sample.GetPixel(x, 100).R).ToArray();
            if (scene.R == 118)
            {
                int firstDash = Enumerable.Range(1, runs.Length - 1)
                    .FirstOrDefault(i => runs[i] == 0 && runs[i - 1] == 118, -1);
                dashLengthsCorrect = firstDash >= 0 && runs.Skip(firstDash)
                    .Select((color, i) => color == (i % 8 < 3 ? 0 : i % 8 < 6 ? 255 : 118)).All(match => match);
            }
            else
            {
                byte contrast = scene.R == 255 ? (byte)0 : (byte)255;
                dashLengthsCorrect = runs.Count(color => color == contrast) is > 50 and < 100;
            }
            onePixel = Enumerable.Range(110, 220).All(x => sample.GetPixel(x, 101).R == scene.R);

            noSizeLabel = Enumerable.Range(74, 23).All(y =>
                Enumerable.Range(100, 106).All(x => sample.GetPixel(x, y).R == background));
            Native.SendMessage(overlay.Handle, 0x0204, 2, 0);
            canceledByRightClick = overlay.DialogResult == DialogResult.Cancel;
            if (!canceledByRightClick) overlay.Close();
        };

        try
        {
            timer.Start();
            Require(overlay.ShowDialog() == DialogResult.Cancel && canceledByRightClick && overlay.Selection.IsEmpty, "right-click cancels drag");
            Require(dim ? background < scene.R : background == scene.R, "optional background dimming");
            Require(onePixel && dashLengthsCorrect, "thin 6px / 2px high-contrast dashed border");
            Require(noSizeLabel, "no dimensions label above selection");
            report.Add($"right-click cancel, dim={dim}, black-and-white dashed border verified on background R={scene.R}");
        }
        finally { Cursor.Position = oldCursor; }
    }

    private static void TestCornerCleanup(List<string> report)
    {
        const int width = 32;
        const int height = 32;
        const int stride = width * 4;
        var pixels = new byte[stride * height];
        for (int index = 3; index < pixels.Length; index += 4) pixels[index] = 255;
        for (int y = 0; y < 3; y++)
        for (int x = 0; x < 3; x++)
            pixels[y * stride + x * 4 + 3] = 31;

        int edge = 2 * stride + 2 * 4;
        pixels[edge + 3] = 43;
        int interior = 6 * stride + 6 * 4;
        pixels[interior + 3] = 25;

        CornerCleanup.RemoveShadow(pixels, stride, width, height, 96);
        Require(pixels[3] == 0, "outer dark remainder cleared");
        Require(pixels[edge + 3] == 43, "anti-aliased pixels touching the window contour preserved");
        Require(pixels[interior + 3] == 25, "untouched interior alpha");
        report.Add("corner isolation verified: outside shadow removed, contour and interior alpha preserved");
    }

    private static void TestSettingsAndEncoding(Bitmap bitmap, Settings settings, string directory)
    {
        var defaults = new Settings();
        Require(defaults.ScreenKey.ToString() == "Alt + Shift + 1" &&
            defaults.WindowKey.ToString() == "Alt + Shift + 2" &&
            defaults.RegionKey.ToString() == "Alt + Shift + 3" && defaults.HideToTrayOnClose,
            "number keys and tray default");
        var loaded = System.Text.Json.JsonSerializer.Deserialize<Settings>(
            """{"WebPLossless":false,"ScreenKey":{"Modifiers":2,"Key":116}}""");
        Require(loaded is { Lossless: false } && loaded.ScreenKey == new Shortcut(2, Keys.F5),
            "legacy lossless and saved hotkey are retained");
        var time = DateTimeOffset.Now;
        var capture = settings with { SaveFolder = directory, Format = ImageType.Jpg, Quality = 35 };
        var fallback = File.ReadAllBytes(CaptureOutput.Save(bitmap, capture with { Lossless = true }, time));
        var highest = File.ReadAllBytes(CaptureOutput.Save(bitmap, capture with { Lossless = false, Quality = 100 }, time));
        var ordinary = File.ReadAllBytes(CaptureOutput.Save(bitmap, capture with { Lossless = false }, time));
        Require(fallback.SequenceEqual(highest) && !fallback.SequenceEqual(ordinary), "JPG fallback produces quality-100 output");
        var webp = File.ReadAllBytes(CaptureOutput.Save(bitmap, capture with { Format = ImageType.WebP, Lossless = true }, time));
        Require(webp.AsSpan().IndexOf("VP8L"u8) >= 0, "WebP uses the lossless bitstream");
    }

    private static void Require(bool result, string check)
    {
        if (!result) throw new InvalidOperationException($"Probe failed: {check}");
    }
}
