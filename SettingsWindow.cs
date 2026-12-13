using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace Shotfy;

internal sealed class SettingsWindow : Form
{
    private static readonly Color Paper = Color.FromArgb(252, 254, 255);
    private static readonly Color Sidebar = Color.FromArgb(239, 247, 250);
    private static readonly Color Line = Color.FromArgb(198, 219, 228);
    private static readonly Color Ink = Color.FromArgb(20, 46, 59);
    private static readonly Color Muted = Color.FromArgb(68, 100, 114);
    private static readonly Color Accent = Color.FromArgb(7, 108, 144);
    private readonly Panel body = new() { Location = new Point(140, 0), Size = new Size(500, 359), BackColor = Paper };
    private readonly Button[] navigation;
    private readonly Panel[] pages;
    private readonly Label feedback;
    private readonly ToolTip details = new();
    private readonly CheckBox startup;
    private readonly CheckBox notifications;
    private readonly CheckBox screenSound;
    private readonly CheckBox windowSound;
    private readonly CheckBox regionSound;
    private readonly Label updateVersions;
    private readonly Label updateState;
    private readonly Button updateCheck;
    private readonly Button releaseLink;
    private readonly Icon appIcon = new(Path.Combine(AppContext.BaseDirectory, "Assets", "shotfy.ico"));
    private readonly Image brand = Image.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "shotfy.png"));

    public event Action? UpdateRequested;
    private readonly Choice delay;
    private readonly CheckBox autoSave;
    private readonly CheckBox dimRegionBackground;
    private readonly CheckBox autoCopy;
    private readonly TextBox folder;
    private readonly TextBox fileNamePattern;
    private readonly Label fileNameExample;
    private readonly Choice format;
    private readonly TrackBar quality;
    private readonly Label qualityValue;
    private readonly CheckBox lossless;
    private readonly Choice background;
    private readonly Button colorButton;
    private readonly CheckBox shadow;
    private readonly ShortcutField screenKey;
    private readonly ShortcutField windowKey;
    private readonly ShortcutField regionKey;
    private Color backgroundColor;
    private readonly Func<Settings, bool, string?> save;

    public SettingsWindow(Settings settings, string status, Func<Settings, bool, string?> save, Action<bool> editingShortcut)
    {
        this.save = save;
        Font = UiFonts.Regular;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        Icon = appIcon;
        ShowIcon = true;
        Text = "shotfy 환경설정";
        BackColor = Paper;
        ForeColor = Ink;

        var sidebar = new Panel { BackColor = Sidebar, Bounds = new Rectangle(0, 0, 139, 420) };
        sidebar.Controls.Add(new PictureBox
        {
            Bounds = new Rectangle(15, 25, 28, 28), Image = brand, SizeMode = PictureBoxSizeMode.Zoom
        });
        sidebar.Controls.Add(LabelAt("shotfy", 51, 23, 84, 32));
        Controls.Add(sidebar);
        Controls.Add(new Panel { BackColor = Line, Bounds = new Rectangle(139, 0, 1, 420) });
        Controls.Add(body);
        var drag = new Panel { Bounds = new Rectangle(140, 0, 384, 25), BackColor = Paper, TabStop = false };
        drag.MouseDown += DragWindow;
        sidebar.MouseDown += DragWindow;
        var minimize = ButtonAt("−", 536, 5, 46, 30);
        minimize.AccessibleName = "최소화";
        minimize.FlatAppearance.BorderSize = 0;
        minimize.Click += (_, _) => Hide();
        var close = ButtonAt("×", 586, 5, 46, 30);
        close.AccessibleName = "닫기";
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Hide();
        Controls.AddRange([drag, minimize, close]);
        drag.BringToFront();
        minimize.BringToFront();
        close.BringToFront();

        Controls.Add(new Panel { BackColor = Line, Bounds = new Rectangle(140, 358, 500, 1) });

        string[] names = ["일반", "캡처", "윈도우", "저장", "단축키"];
        pages = names.Select(name => new Panel { Dock = DockStyle.Fill, BackColor = Paper, Visible = false }).ToArray();
        body.Controls.AddRange(pages);
        navigation = names.Select((name, index) =>
        {
            var button = ButtonAt(name, 9, 72 + index * 36, 121, 32);
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(12, 0, 0, 0);
            button.BackColor = Sidebar;
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) => SelectPage(index);
            sidebar.Controls.Add(button);
            return button;
        }).ToArray();

        var general = pages[0];
        Heading(general, "일반");
        startup = CheckAt("Windows 로그인 시 트레이에서 시작", 24, 77, Settings.StartsWithWindows());
        notifications = CheckAt("캡처 완료 알림 표시", 24, 112, settings.Notify);
        updateVersions = LabelAt("", 24, 180, 446, 28);
        updateState = LabelAt("", 24, 207, 446, 28, small: true, color: Muted);
        updateCheck = ButtonAt("업데이트 확인", 24, 246, 116, 30);
        updateCheck.Click += (_, _) => UpdateRequested?.Invoke();
        releaseLink = ButtonAt("릴리즈 열기", 150, 246, 102, 30);
        releaseLink.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(ReleaseUpdates.ReleasesUrl) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { ShowFeedback("릴리즈 페이지를 열 수 없습니다.", true); }
        };
        general.Controls.AddRange([startup, notifications, updateVersions, updateState, updateCheck, releaseLink]);
        SetUpdateStatus(null, "확인 대기 중", false);

        var capture = pages[1];
        Heading(capture, "캡처");
        delay = SelectAt(["즉시", "3초", "5초", "10초"], 306, 76, 148);
        UpdateDelay(settings.Delay);
        autoCopy = CheckAt("클립보드에 자동 복사", 24, 111, settings.AutoCopy);
        autoSave = CheckAt("파일로 자동 저장", 24, 145, settings.AutoSave);
        dimRegionBackground = CheckAt("영역 선택 중 바깥 배경 어둡게", 24, 179, settings.DimRegionBackground);
        screenSound = CheckAt("전체화면 캡처", 24, 261, settings.PlayScreenSound, 138);
        windowSound = CheckAt("활성 윈도우 캡처", 169, 261, settings.PlayWindowSound, 157);
        regionSound = CheckAt("영역 캡처", 335, 261, settings.PlayRegionSound, 134);
        capture.Controls.AddRange([LabelAt("카운트다운", 24, 74, 210, 30), delay, autoCopy, autoSave, dimRegionBackground,
            LabelAt("캡처 시 사운드 재생", 24, 232, 360, 26), screenSound, windowSound, regionSound]);

        var window = pages[2];
        Heading(window, "윈도우");
        backgroundColor = settings.BackgroundColor;
        background = SelectAt(["투명", "단색"], 284, 81, 110);
        background.SelectedIndex = settings.SolidBackground ? 1 : 0;
        colorButton = ButtonAt("색상", 400, 80, 70, 30);
        colorButton.Enabled = background.SelectedIndex == 1;
        shadow = CheckAt("창 모양에 맞춘 그림자 추가", 24, 125, settings.Shadow);
        var preview = new WindowPreview(() => (background.SelectedIndex == 1 ? backgroundColor : Color.Transparent, shadow.Checked))
        {
            Bounds = new Rectangle(24, 173, 446, 153)
        };
        window.Controls.AddRange([LabelAt("창 바깥 배경", 24, 78, 220, 34), background, colorButton, shadow, preview]);
        background.SelectedIndexChanged += (_, _) => { colorButton.Enabled = background.SelectedIndex == 1; preview.Invalidate(); };
        shadow.CheckedChanged += (_, _) => preview.Invalidate();
        colorButton.Click += (_, _) =>
        {
            using var picker = new ColorDialog { Color = backgroundColor, FullOpen = true };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            backgroundColor = picker.Color;
            preview.Invalidate();
        };

        var storage = pages[3];
        Heading(storage, "저장");
        folder = new TextBox { Text = settings.SaveFolder, Bounds = new Rectangle(24, 94, 356, 29), BorderStyle = BorderStyle.FixedSingle };
        var browse = ButtonAt("찾아보기", 388, 91, 82, 28);
        browse.Click += (_, _) =>
        {
            using var picker = new FolderBrowserDialog { SelectedPath = folder.Text };
            if (picker.ShowDialog(this) == DialogResult.OK) folder.Text = picker.SelectedPath;
        };

        fileNamePattern = new TextBox
        {
            Text = settings.FileNamePattern ?? "",
            PlaceholderText = "기본 파일명 사용",
            AccessibleName = "파일명 규칙",
            Bounds = new Rectangle(24, 150, 446, 28),
            BorderStyle = BorderStyle.FixedSingle
        };
        fileNameExample = LabelAt("", 24, 171, 446, 28, small: true, color: Muted);
        fileNameExample.AccessibleName = "파일명 미리보기";
        var tokens = LabelAt("Y%  M%  D%  h%  m%  s%  n%", 225, 120, 245, 25, small: true, color: Muted);
        const string tokenHelp = "Y% 연도 4자리 · M% 월 · D% 일\nh% 시 · m% 분 · s% 초 · n% 밀리초 앞 2자리";
        details.SetToolTip(tokens, tokenHelp);
        details.SetToolTip(fileNamePattern, tokenHelp);

        format = SelectAt(["PNG", "JPG", "WebP"], 306, 199, 164);
        format.SelectedIndex = (int)settings.Format;
        qualityValue = LabelAt("", 427, 235, 43, 31, small: true, color: Muted);
        quality = new ThemedTrackBar
        {
            Bounds = new Rectangle(274, 233, 148, 33), Minimum = 1, Maximum = 100,
            Value = Math.Clamp(settings.Quality, 1, 100), TickStyle = TickStyle.None,
            AutoSize = false, AccessibleName = "손실 압축 품질", SmallChange = 1, LargeChange = 10
        };
        quality.ValueChanged += (_, _) => qualityValue.Text = $"{quality.Value}%";
        qualityValue.Text = $"{quality.Value}%";
        lossless = CheckAt("WebP 무손실", 24, 269, settings.WebPLossless);
        format.SelectedIndexChanged += (_, _) => { UpdateFormat(); UpdateFileNameExample(); };
        fileNamePattern.TextChanged += (_, _) => UpdateFileNameExample();
        lossless.CheckedChanged += (_, _) => UpdateFormat();
        UpdateFormat();
        UpdateFileNameExample();
        storage.Controls.AddRange([LabelAt("저장 폴더", 24, 67, 180, 24), folder, browse,
            LabelAt("파일명 규칙", 24, 119, 195, 26), tokens, fileNamePattern, fileNameExample,
            LabelAt("이미지 형식", 24, 195, 220, 34), format,
            LabelAt("손실 압축 품질", 24, 232, 220, 35), quality, qualityValue, lossless,
            LabelAt("JPG는 투명 영역을 지정한 배경색으로 채웁니다.", 24, 308, 446, 28, small: true, color: Muted)]);


        var shortcuts = pages[4];
        Heading(shortcuts, "단축키", "입력 칸을 선택한 뒤 원하는 키 조합을 누르세요.");
        screenKey = KeyRow(shortcuts, "전체화면 캡처", 108, settings.ScreenKey);
        windowKey = KeyRow(shortcuts, "활성 윈도우 캡처", 152, settings.WindowKey);
        regionKey = KeyRow(shortcuts, "영역 캡처", 196, settings.RegionKey);
        shortcuts.Controls.Add(LabelAt("Backspace 또는 Delete를 누르면 단축키가 해제됩니다.", 24, 251, 446, 34, small: true, color: Muted));

        foreach (var field in new[] { screenKey, windowKey, regionKey })
        {
            field.Enter += (_, _) => editingShortcut(true);
            field.Leave += (_, _) => editingShortcut(false);
        }
        Deactivate += (_, _) => editingShortcut(false);
        Activated += (_, _) =>
            editingShortcut(screenKey.Focused || windowKey.Focused || regionKey.Focused);

        feedback = LabelAt(status, 162, 367, 354, 45, small: true, color: Muted);
        feedback.AutoEllipsis = true;
        Controls.Add(feedback);
        var apply = ButtonAt("저장", 526, 371, 90, 34);
        apply.ForeColor = Color.White;
        apply.BackColor = Accent;
        apply.FlatAppearance.BorderSize = 0;
        apply.FlatAppearance.MouseOverBackColor = Color.FromArgb(6, 86, 116);
        apply.Click += (_, _) => Apply();
        Controls.Add(apply);
        SelectPage(0);
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        Native.ReleaseCapture();
        Native.SendMessage(Handle, 0x00A1, 2, 0);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (ClientSize.Width < 20 || ClientSize.Height < 20) return;
        using var outline = RoundRect(ClientRectangle, Math.Max(8, 12 * DeviceDpi / 96));
        Region = new Region(outline);
    }

    private static GraphicsPath RoundRect(Rectangle area, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(area.Left, area.Top, diameter, diameter, 180, 90);
        path.AddArc(area.Right - diameter, area.Top, diameter, diameter, 270, 90);
        path.AddArc(area.Right - diameter, area.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(area.Left, area.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void DrawText(Graphics graphics, string text, Font font, Color color, Rectangle bounds,
        StringAlignment horizontal, bool wrap = false)
    {
        if (string.IsNullOrEmpty(text)) return;

        using var brush = new SolidBrush(color);
        using var format = new StringFormat
        {
            Alignment = horizontal,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap
        };
        using var outlines = new GraphicsPath();
        using var family = font.FontFamily;
        // Rasterize the glyph outlines so small text does not go through the grid-fitted bitmap path.
        outlines.AddString(text, family, (int)font.Style, font.SizeInPoints * graphics.DpiY / 72, bounds, format);

        var state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.SetClip(bounds, CombineMode.Intersect);
            graphics.FillPath(brush, outlines);
        }
        finally { graphics.Restore(state); }
    }

    private sealed class SmoothLabel : Label
    {
        protected override void OnPaint(PaintEventArgs e) =>
            DrawText(e.Graphics, Text, Font, ForeColor, ClientRectangle, StringAlignment.Near, AutoEllipsis);
    }

    private sealed class SmoothCheckBox : CheckBox
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Paper);
            var side = Math.Max(13, 16 * DeviceDpi / 96);
            var square = new Rectangle(1, (Height - side) / 2, side, side);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var shape = RoundRect(square, Math.Max(3, side / 4));
            using var fill = new SolidBrush(!Enabled ? Sidebar : Checked ? Accent : Paper);
            using var border = new Pen(Checked && Enabled ? Accent : Line);
            e.Graphics.FillPath(fill, shape);
            e.Graphics.DrawPath(border, shape);
            if (Checked)
            {
                using var tick = new Pen(Enabled ? Color.White : Muted, 1.6f)
                {
                    StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
                };
                e.Graphics.DrawLines(tick, [new PointF(square.X + side * .23f, square.Y + side * .52f),
                    new PointF(square.X + side * .44f, square.Y + side * .72f), new PointF(square.X + side * .78f, square.Y + side * .31f)]);
            }
            var bounds = Rectangle.FromLTRB(side + 9, 0, Width, Height);
            DrawText(e.Graphics, Text, Font, Enabled ? ForeColor : Muted, bounds, StringAlignment.Near);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
        }
    }

    private class RoundedButton : Button
    {
        private bool hovered;

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent?.BackColor ?? Paper);
            using var outline = RoundRect(Rectangle.Inflate(ClientRectangle, -1, -1), 7);
            using var fill = new SolidBrush(hovered && Enabled ? FlatAppearance.MouseOverBackColor : BackColor);
            e.Graphics.FillPath(fill, outline);
            if (FlatAppearance.BorderSize > 0 || (Focused && ShowFocusCues))
            {
                using var border = new Pen(Focused && ShowFocusCues ? Accent : Line);
                e.Graphics.DrawPath(border, outline);
            }

            var textBounds = Rectangle.FromLTRB(Padding.Left, 0, Width - Padding.Right, Height);
            var alignment = TextAlign == ContentAlignment.MiddleLeft ? StringAlignment.Near : StringAlignment.Center;
            DrawText(e.Graphics, Text, Font, Enabled ? ForeColor : Muted, textBounds, alignment);
        }
    }


    private void UpdateFileNameExample()
    {
        try
        {
            var example = CaptureOutput.GetFileName(fileNamePattern.Text, (ImageType)format.SelectedIndex, DateTimeOffset.Now);
            fileNameExample.Text = $"미리보기  {example}";
            fileNameExample.ForeColor = Muted;
        }
        catch (FormatException ex)
        {
            fileNameExample.Text = ex.Message;
            fileNameExample.ForeColor = Color.FromArgb(153, 51, 46);
        }
    }

    private void Apply()
    {
        if (!Path.IsPathFullyQualified(folder.Text.Trim()))
        {
            SelectPage(3);
            folder.Focus();
            ShowFeedback("저장 폴더의 전체 경로를 입력하세요.", error: true);
            return;
        }
        try
        {
            CaptureOutput.GetFileName(fileNamePattern.Text, (ImageType)format.SelectedIndex, DateTimeOffset.Now);
        }
        catch (FormatException ex)
        {
            SelectPage(3);
            fileNamePattern.Focus();
            ShowFeedback(ex.Message, error: true);
            return;
        }

        var updated = new Settings
        {
            Notify = notifications.Checked,
            PlayScreenSound = screenSound.Checked,
            PlayWindowSound = windowSound.Checked,
            PlayRegionSound = regionSound.Checked,
            AutoSave = autoSave.Checked,
            DimRegionBackground = dimRegionBackground.Checked,
            AutoCopy = autoCopy.Checked,
            SaveFolder = folder.Text.Trim(),
            FileNamePattern = string.IsNullOrWhiteSpace(fileNamePattern.Text) ? null : fileNamePattern.Text,
            Format = (ImageType)format.SelectedIndex,
            Quality = quality.Value,
            WebPLossless = lossless.Checked,
            Delay = new[] { 0, 3, 5, 10 }[delay.SelectedIndex],
            SolidBackground = background.SelectedIndex == 1,
            Background = ColorTranslator.ToHtml(backgroundColor),
            Shadow = shadow.Checked,
            ScreenKey = screenKey.Value,
            WindowKey = windowKey.Value,
            RegionKey = regionKey.Value
        };
        string? error = save(updated, startup.Checked);
        ShowFeedback(error ?? "설정을 저장했습니다.", error is not null);
    }

    private void ShowFeedback(string message, bool error)
    {
        feedback.Text = message;
        feedback.ForeColor = error ? Color.FromArgb(153, 51, 46) : Accent;
        details.SetToolTip(feedback, message);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            details.Dispose();
            brand.Dispose();
            appIcon.Dispose();
        }
        base.Dispose(disposing);
    }

    public void UpdateDelay(int value) => delay.SelectedIndex = Math.Max(0, Array.IndexOf(new[] { 0, 3, 5, 10 }, value));

    private void UpdateFormat()
    {
        lossless.Enabled = format.SelectedIndex == (int)ImageType.WebP;
        quality.Enabled = format.SelectedIndex == (int)ImageType.Jpg || (lossless.Enabled && !lossless.Checked);
    }

    private void SelectPage(int index)
    {
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].Visible = i == index;
            navigation[i].BackColor = i == index ? Color.FromArgb(218, 239, 247) : Sidebar;
            navigation[i].ForeColor = i == index ? Accent : Ink;
        }
        pages[index].BringToFront();
    }

    private static void Heading(Panel page, string title, string? description = null)
    {
        page.Controls.Add(LabelAt(title, 24, 25, 452, 36));
        if (description is not null) page.Controls.Add(LabelAt(description, 24, 67, 452, 26, color: Muted));
    }

    private static Label LabelAt(string text, int x, int y, int width, int height, bool small = false, Color? color = null) =>
        new SmoothLabel()
        {
            Text = text, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(x, y, width, height),
            ForeColor = color ?? Ink, Font = small ? UiFonts.Small : UiFonts.Regular,
            UseCompatibleTextRendering = true
        };

    private static Button ButtonAt(string text, int x, int y, int width, int height)
    {
        var button = new RoundedButton
        {
            Text = text, Bounds = new Rectangle(x, y, width, height), FlatStyle = FlatStyle.Flat,
            BackColor = Paper, ForeColor = Ink, UseCompatibleTextRendering = true, Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = Line;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(225, 242, 248);
        return button;
    }

    public void SetUpdateStatus(Version? latest, string message, bool checking)
    {
        var latestText = latest is null ? "—" : ReleaseUpdates.Display(latest);
        updateVersions.Text = $"현재  {ReleaseUpdates.Display(ReleaseUpdates.Current)}    최신  {latestText}";
        updateState.Text = message;
        updateState.ForeColor = latest > ReleaseUpdates.Current ? Accent : Muted;
        updateCheck.Enabled = !checking;
        releaseLink.Visible = latest > ReleaseUpdates.Current;
    }

    private static Choice SelectAt(string[] options, int x, int y, int width) =>
        new(options)
        {
            Bounds = new Rectangle(x, y, width, 29), TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(9, 0, 22, 0), BackColor = Paper, ForeColor = Ink,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand
        };

    private static CheckBox CheckAt(string text, int x, int y, bool enabled, int width = 350) =>
        new SmoothCheckBox { Text = text, Checked = enabled, Bounds = new Rectangle(x, y, width, 30), Cursor = Cursors.Hand };

    private sealed class Choice : RoundedButton
    {
        private readonly ContextMenuStrip popup = new()
        {
            ShowImageMargin = false,
            Renderer = CreateMenuRenderer()
        };
        private int selectedIndex = -1;
        public event EventHandler? SelectedIndexChanged;

        public Choice(string[] options)
        {
            AccessibleRole = AccessibleRole.ComboBox;
            popup.Font = UiFonts.Regular;
            foreach (string option in options)
            {
                int index = popup.Items.Count;
                var item = new ToolStripMenuItem(option);
                item.Click += (_, _) => SelectedIndex = index;
                popup.Items.Add(item);
            }

            Click += (_, _) =>
            {
                popup.MinimumSize = new Size(Width, 0);
                popup.Show(this, new Point(0, Height));
            };
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            get => selectedIndex;
            set
            {
                if (selectedIndex == value || (uint)value >= popup.Items.Count) return;
                selectedIndex = value;
                Text = popup.Items[value].Text;
                for (int i = 0; i < popup.Items.Count; i++)
                    popup.Items[i].ForeColor = i == value ? Accent : Ink;
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if (keys is Keys.Down or Keys.Up)
            {
                SelectedIndex = Math.Clamp(SelectedIndex + (keys == Keys.Down ? 1 : -1), 0, popup.Items.Count - 1);
                return true;
            }
            if (keys is Keys.F4 or (Keys.Alt | Keys.Down))
            {
                PerformClick();
                return true;
            }
            return base.ProcessCmdKey(ref message, keys);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var x = Width - 14 * DeviceDpi / 96;
            var y = Height / 2;
            var size = Math.Max(3, 4 * DeviceDpi / 96);
            using var pen = new Pen(Muted, 1.4f);
            e.Graphics.DrawLines(pen, [new Point(x - size, y - 2), new Point(x, y + 2), new Point(x + size, y - 2)]);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) popup.Dispose();
            base.Dispose(disposing);
        }
    }

    internal static Color ThemeInk => Ink;
    internal static ToolStripRenderer CreateMenuRenderer() => new ToolStripProfessionalRenderer(new ChoiceColors());

    private sealed class ThemedTrackBar : TrackBar
    {
        public ThemedTrackBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Paper);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int x = 9 * DeviceDpi / 96;
            int y = Height / 2;
            int end = Width - x;
            int thumb = x + (int)Math.Round((end - x) * (Value - Minimum) / (double)(Maximum - Minimum));
            using var rail = new Pen(Line, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var filled = new Pen(Enabled ? Accent : Muted, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.DrawLine(rail, x, y, end, y);
            e.Graphics.DrawLine(filled, x, y, thumb, y);
            using var grip = new SolidBrush(Enabled ? Accent : Muted);
            float radius = 5.5f * DeviceDpi / 96;
            e.Graphics.FillEllipse(grip, thumb - radius, y - radius, radius * 2, radius * 2);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
        }

        protected override void OnValueChanged(EventArgs e)
        {
            base.OnValueChanged(e);
            Invalidate();
        }
    }

    private sealed class ChoiceColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Paper;
        public override Color MenuBorder => Line;
        public override Color MenuItemSelected => Sidebar;
        public override Color MenuItemBorder => Sidebar;
    }

    private static ShortcutField KeyRow(Panel page, string label, int y, Shortcut shortcut)
    {
        var field = new ShortcutField(shortcut) { Bounds = new Rectangle(306, y + 1, 164, 29), AccessibleName = label };
        page.Controls.AddRange([LabelAt(label, 24, y - 4, 240, 33), field]);
        return field;
    }

    private sealed class ShortcutField : RoundedButton
    {
        public Shortcut Value { get; private set; }

        public ShortcutField(Shortcut value)
        {
            Value = value;
            Text = Value.ToString();
            BackColor = Paper;
            AccessibleRole = AccessibleRole.Text;
            TextAlign = ContentAlignment.MiddleLeft;
            Padding = new Padding(9, 0, 9, 0);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderColor = Line;
            FlatAppearance.MouseOverBackColor = Sidebar;
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            var key = keys & Keys.KeyCode;
            if (key is Keys.Escape or Keys.Tab || key is Keys.ShiftKey or Keys.ControlKey or Keys.Menu)
                return base.ProcessCmdKey(ref message, keys);
            Value = key is Keys.Delete or Keys.Back ? default : Shortcut.FromKeys(keys);
            Text = Value.ToString();
            Invalidate();
            return true;
        }
    }

    private sealed class WindowPreview(Func<(Color Background, bool Shadow)> options) : Control
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var (background, shadow) = options();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(background.A == 0 ? Color.FromArgb(246, 250, 252) : background);
            if (background.A == 0)
            {
                using var square = new SolidBrush(Color.FromArgb(226, 240, 245));
                for (int y = 0; y < Height; y += 15)
                for (int x = (y / 15 % 2) * 15; x < Width; x += 30)
                    e.Graphics.FillRectangle(square, x, y, 15, 15);
            }

            var bounds = new Rectangle((Width - 236) / 2, (Height - 108) / 2, 236, 108);
            if (shadow)
            {
                for (int spread = 15; spread >= 1; spread--)
                {
                    var area = Rectangle.Inflate(bounds, spread, spread);
                    area.Offset(0, 4);
                    using var outline = RoundRect(area, 10 + spread);
                    using var tint = new SolidBrush(Color.FromArgb(7, 22, 52, 69));
                    e.Graphics.FillPath(tint, outline);
                }
            }
            using var shape = RoundRect(bounds, 10);
            using var fill = new SolidBrush(Paper);
            using var border = new Pen(Line);
            e.Graphics.FillPath(fill, shape);
            e.Graphics.DrawPath(border, shape);
            e.Graphics.DrawLine(border, bounds.Left, bounds.Top + 29, bounds.Right, bounds.Top + 29);
            using var dot = new SolidBrush(Accent);
            e.Graphics.FillEllipse(dot, bounds.Left + 13, bounds.Top + 12, 6, 6);
            DrawText(e.Graphics, "미리보기", UiFonts.Regular, Ink, new Rectangle(bounds.Left, bounds.Top + 31, bounds.Width, bounds.Height - 31), StringAlignment.Center);
        }

    }
}
