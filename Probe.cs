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
                    var path = CaptureOutput.Save(transparent, settings with { Format = format, WebPLossless = lossless, Quality = 76 }, DateTimeOffset.Now);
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
                using var ui = new SettingsWindow(settings with { Format = ImageType.Jpg }, "", (updated, _) => { applied = updated; return null; }, _ => { });
                ui.Show();
                await Task.Delay(200);
                using (var screenshot = await WindowCapture.CaptureAsync(ui.Handle, CancellationToken.None))
                {
                    screenshot.Save(Path.Combine(directory, "preferences.png"), ImageFormat.Png);
                    var tones = new HashSet<int>();
                    var text = new Rectangle(188 * ui.DeviceDpi / 96, 80 * ui.DeviceDpi / 96,
                        212 * ui.DeviceDpi / 96, 20 * ui.DeviceDpi / 96);
                    for (int y = text.Top; y < text.Bottom; y++)
                    for (int x = text.Left; x < text.Right; x++)
                        tones.Add(screenshot.GetPixel(x, y).ToArgb());

                    Require(tones.Count >= 12, $"smoothed preferences text ({tones.Count} colors)");
                    report.Add($"antialiased preferences text verified ({tones.Count} colors)");
                }

                var windowButton = ui.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<Button>())
                    .First(button => button.Text == "윈도우");
                windowButton.PerformClick();
                await Task.Delay(140);
                using (var screenshot = await WindowCapture.CaptureAsync(ui.Handle, CancellationToken.None))
                    screenshot.Save(Path.Combine(directory, "preferences-window.png"), ImageFormat.Png);
                var tabs = ui.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<Button>()).ToArray();
                tabs.First(button => button.Text == "캡처").PerformClick();
                var dim = ui.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<Panel>())
                    .SelectMany(panel => panel.Controls.OfType<CheckBox>())
                    .Single(box => box.Text.Contains("배경 어둡게"));
                Require(dim.Checked, "existing dim behavior is the default");
                dim.Checked = false;
                ui.Controls.OfType<Button>().Single(button => button.Text == "저장").PerformClick();
                Require(applied?.DimRegionBackground == false, "dim preference passed through settings");
                var captureChoices = dim.Parent!.Controls.OfType<CheckBox>().ToArray();
                captureChoices.Single(box => box.Text == "전체화면 캡처").Checked = false;
                captureChoices.Single(box => box.Text == "활성 윈도우 캡처").Checked = true;
                captureChoices.Single(box => box.Text == "영역 캡처").Checked = true;
                ui.Controls.OfType<Button>().Single(button => button.Text == "저장").PerformClick();
                Require(applied != null && !applied.PlaysSound(CaptureMode.Screen) &&
                    applied.PlaysSound(CaptureMode.Window) && applied.PlaysSound(CaptureMode.Region),
                    "capture sound settings are independent");
                Require(ReleaseUpdates.ParseTag("v1.0.2") > ReleaseUpdates.Current &&
                    ReleaseUpdates.ParseTag("v1.0.1") == ReleaseUpdates.Current, "release version ordering");
                bool checkedManually = false;
                ui.UpdateRequested += () => checkedManually = true;
                tabs.First(button => button.Text == "일반").PerformClick();
                ui.SetUpdateStatus(ReleaseUpdates.ParseTag("v1.0.2"), "업데이트 있음", false);
                ui.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<Panel>())
                    .SelectMany(panel => panel.Controls.OfType<Button>()).Single(button => button.Text == "업데이트 확인").PerformClick();
                Require(checkedManually, "manual update check");
                report.Add("sound settings, version comparison and manual update control verified");

                tabs.First(button => button.Text == "저장").PerformClick();
                var storage = ui.Controls.OfType<Panel>().SelectMany(panel => panel.Controls.OfType<Panel>())
                    .Single(panel => panel.Controls.OfType<TextBox>().Any(box => box.AccessibleName == "파일명 규칙"));
                var fileRule = storage.Controls.OfType<TextBox>().Single(box => box.AccessibleName == "파일명 규칙");
                var fileExample = storage.Controls.OfType<Label>().Single(label => label.AccessibleName == "파일명 미리보기");
                var apply = ui.Controls.OfType<Button>().Single(button => button.Text == "저장");
                fileRule.Text = "invalid/name";
                apply.PerformClick();
                Require(applied?.FileNamePattern == null, "invalid filename rule cannot be saved");
                fileRule.Text = "shot_Y%-M%-D%_h%-m%-s%_n%";
                Require(fileExample.Text.Contains("shot_") && fileExample.Text.EndsWith(".jpg") && !fileExample.Text.Contains('%'),
                    "filename preview displays the expanded name");
                var quality = storage.Controls.OfType<TrackBar>().Single();
                Require(quality.Enabled && !storage.Controls.OfType<NumericUpDown>().Any(), "lossy quality uses a slider");
                quality.Value = 72;
                apply.PerformClick();
                Require(applied?.Quality == 72, "slider saves the active compression quality");
                Require(applied?.FileNamePattern == fileRule.Text, "filename rule is passed to settings");
                await Task.Delay(140);
                using (var screenshot = await WindowCapture.CaptureAsync(ui.Handle, CancellationToken.None))
                    screenshot.Save(Path.Combine(directory, "preferences-storage.png"), ImageFormat.Png);

                tabs.First(button => button.Text == "단축키").PerformClick();
                await Task.Delay(140);
                using (var screenshot = await WindowCapture.CaptureAsync(ui.Handle, CancellationToken.None))
                    screenshot.Save(Path.Combine(directory, "preferences-hotkeys.png"), ImageFormat.Png);

                foreach (string name in new[] { "최소화", "닫기" })
                {
                    var button = ui.Controls.OfType<Button>().Single(button => button.AccessibleName == name);
                    Require(button.Width >= 46 * ui.DeviceDpi / 96 && button.Height >= 30 * ui.DeviceDpi / 96,
                        $"larger {name} target");
                    button.PerformClick();
                    Require(!ui.Visible && !ui.IsDisposed, $"{name} hides preferences");
                    ui.Show();
                    Require(ui.Visible, $"preferences reopen after {name}");
                }
                report.Add("both enlarged window buttons hide preferences and allow reopening");

                report.Add($"preferences rendered, font={UiFonts.Regular.Name}");
                Require((UiFonts.Regular.Name is "Malgun Gothic" or "맑은 고딕") &&
                    UiFonts.Regular.Style == FontStyle.Regular && UiFonts.Small.Style == FontStyle.Regular &&
                    UiFonts.Regular.SizeInPoints == 11.25f && UiFonts.Small.SizeInPoints == 9.75f,
                    "Malgun Gothic normal weight at 15 and 13 pixels");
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

    private static void Require(bool result, string check)
    {
        if (!result) throw new InvalidOperationException($"Probe failed: {check}");
    }
}
