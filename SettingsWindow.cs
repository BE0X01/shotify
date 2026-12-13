using System.Diagnostics;
using System.Windows;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfButton = System.Windows.Controls.Button;
using WpfTextBox = System.Windows.Controls.TextBox;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfColor = System.Windows.Media.Color;
using WpfBrush = System.Windows.Media.Brush;

namespace Shotfy;

internal partial class SettingsWindow : Window
{
    private static readonly int[] Delays = [0, 3, 5, 10];
    private readonly Func<Settings, bool, string?> save;
    private readonly Action<bool> editingShortcut;
    private readonly WpfButton[] tabs;
    private readonly FrameworkElement[] pages;
    private readonly Dictionary<WpfTextBox, Shortcut> shortcuts = new();
    private System.Drawing.Color backgroundColor;
    private Uri? downloadUri;
    private bool initialized;

    public event Action? UpdateRequested;

    public SettingsWindow(Settings settings, string status, Func<Settings, bool, string?> save, Action<bool> editingShortcut)
    {
        this.save = save;
        this.editingShortcut = editingShortcut;
        InitializeComponent();
        ElementHost.EnableModelessKeyboardInterop(this);
        Icon = LoadImage("shotfy.ico");
        BrandIcon.Source = LoadImage("shotfy.png");

        tabs = [GeneralTab, CaptureTab, WindowTab, StorageTab, ShortcutsTab];
        pages = [GeneralPage, CapturePage, WindowPage, StoragePage, ShortcutsPage];
        Startup.IsChecked = Settings.StartsWithWindows();
        Notifications.IsChecked = settings.Notify;
        DelayBox.ItemsSource = new[] { "즉시", "3초", "5초", "10초" };
        UpdateDelay(settings.Delay);
        AutoCopy.IsChecked = settings.AutoCopy;
        AutoSave.IsChecked = settings.AutoSave;
        DimRegion.IsChecked = settings.DimRegionBackground;
        ScreenSound.IsChecked = settings.PlayScreenSound;
        WindowSound.IsChecked = settings.PlayWindowSound;
        RegionSound.IsChecked = settings.PlayRegionSound;

        backgroundColor = settings.BackgroundColor;
        BackgroundBox.ItemsSource = new[] { "투명", "단색" };
        BackgroundBox.SelectedIndex = settings.SolidBackground ? 1 : 0;
        Shadow.IsChecked = settings.Shadow;
        Folder.Text = settings.SaveFolder;
        FileNamePattern.Text = settings.FileNamePattern ?? "";
        FormatBox.ItemsSource = new[] { "PNG", "JPG", "WebP" };
        FormatBox.SelectedIndex = (int)settings.Format;
        Quality.Value = Math.Clamp(settings.Quality, 1, 100);
        Lossless.IsChecked = settings.WebPLossless;
        InitializeShortcut(ScreenKey, settings.ScreenKey);
        InitializeShortcut(WindowKey, settings.WindowKey);
        InitializeShortcut(RegionKey, settings.RegionKey);
        Deactivated += (_, _) => editingShortcut(false);
        Activated += (_, _) => editingShortcut(Keyboard.FocusedElement is WpfTextBox field && shortcuts.ContainsKey(field));

        initialized = true;
        SelectPage(0);
        ShowFeedback(status, false);
        SetUpdateStatus(null, "확인 대기 중", false);
        UpdatePreview(this, new RoutedEventArgs());
        UpdateFormat(this, new RoutedEventArgs());
        ShowQuality(this, new RoutedPropertyChangedEventArgs<double>(0, Quality.Value));
    }

    private static BitmapImage LoadImage(string file)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.UriSource = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", file));
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void SelectTab(object sender, RoutedEventArgs e) =>
        SelectPage(Array.IndexOf(tabs, (WpfButton)sender));

    private void SelectPage(int index)
    {
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
            tabs[i].Background = i == index ? (WpfBrush)FindResource("Hover") : System.Windows.Media.Brushes.Transparent;
        }
        PageTitle.Text = (string)tabs[index].Content;
    }

    public void ShowGeneral() => SelectPage(0);
    public void UpdateDelay(int value) => DelayBox.SelectedIndex = Math.Max(0, Array.IndexOf(Delays, value));

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void HideClick(object sender, RoutedEventArgs e) => Hide();
    private void CheckUpdate(object sender, RoutedEventArgs e) => UpdateRequested?.Invoke();

    private void DownloadUpdate(object sender, RoutedEventArgs e)
    {
        if (downloadUri is null) return;
        try { Process.Start(new ProcessStartInfo(downloadUri.AbsoluteUri) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { ShowFeedback("설치 파일 다운로드를 시작할 수 없습니다.", true); }
    }

    public void SetUpdateStatus(ReleaseInfo? latest, string message, bool checking)
    {
        var latestText = latest is null ? "—" : ReleaseUpdates.Display(latest.Version);
        UpdateVersions.Text = $"현재  {ReleaseUpdates.Display(ReleaseUpdates.Current)}    최신  {latestText}";
        UpdateState.Text = message;
        bool newer = latest?.Version > ReleaseUpdates.Current;
        UpdateState.Foreground = (WpfBrush)FindResource(newer ? "Accent" : "Muted");
        CheckUpdateButton.IsEnabled = !checking;
        downloadUri = newer ? latest?.Installer : null;
        DownloadButton.Visibility = downloadUri is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ChooseFolder(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFolderDialog { InitialDirectory = Folder.Text };
        if (picker.ShowDialog(this) == true) Folder.Text = picker.FolderName;
    }

    private void ChooseColor(object sender, RoutedEventArgs e)
    {
        using var picker = new System.Windows.Forms.ColorDialog { Color = backgroundColor, FullOpen = true };
        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        backgroundColor = picker.Color;
        UpdatePreview(this, e);
    }

    private void UpdatePreview(object sender, RoutedEventArgs e)
    {
        if (!initialized) return;
        bool solid = BackgroundBox.SelectedIndex == 1;
        ColorButton.IsEnabled = solid;
        PreviewBackground.Background = solid
            ? new SolidColorBrush(WpfColor.FromRgb(backgroundColor.R, backgroundColor.G, backgroundColor.B))
            : (WpfBrush)FindResource("Checkerboard");
        PreviewCard.Effect = Shadow.IsChecked == true
            ? new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 4, BlurRadius = 15, Opacity = .24 }
            : null;
    }

    private void UpdateFormat(object sender, RoutedEventArgs e)
    {
        if (!initialized) return;
        var format = (ImageType)FormatBox.SelectedIndex;
        Lossless.IsEnabled = format == ImageType.WebP;
        Quality.IsEnabled = format == ImageType.Jpg || (Lossless.IsEnabled && Lossless.IsChecked != true);
        QualityValue.Foreground = Quality.IsEnabled ? (WpfBrush)FindResource("Muted") : Quality.Foreground;
        UpdateFileName(this, e);
    }

    private void ShowQuality(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (initialized) QualityValue.Text = $"{(int)e.NewValue}%";
    }

    private void UpdateFileName(object sender, RoutedEventArgs e)
    {
        if (!initialized) return;
        try
        {
            string sample = CaptureOutput.GetFileName(FileNamePattern.Text, (ImageType)FormatBox.SelectedIndex, DateTimeOffset.Now);
            FileNameExample.Text = $"미리보기  {sample}";
            FileNameExample.ToolTip = sample;
            FileNameExample.Foreground = (WpfBrush)FindResource("Muted");
        }
        catch (FormatException ex)
        {
            FileNameExample.Text = ex.Message;
            FileNameExample.ToolTip = null;
            FileNameExample.Foreground = System.Windows.Media.Brushes.Firebrick;
        }
    }

    private void InitializeShortcut(WpfTextBox field, Shortcut value)
    {
        shortcuts[field] = value;
        field.Text = value.ToString();
        field.GotKeyboardFocus += (_, _) => editingShortcut(true);
        field.LostKeyboardFocus += (_, _) => editingShortcut(false);
        field.PreviewKeyDown += RecordShortcut;
    }

    private void RecordShortcut(object sender, WpfKeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Tab or Key.Escape or Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or
            Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        int virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey == 0) return;

        var modifiers = Keyboard.Modifiers;
        var field = (WpfTextBox)sender;
        shortcuts[field] = key is Key.Delete or Key.Back ? default : new Shortcut(
            (uint)((modifiers.HasFlag(ModifierKeys.Alt) ? 1 : 0) |
                (modifiers.HasFlag(ModifierKeys.Control) ? 2 : 0) |
                (modifiers.HasFlag(ModifierKeys.Shift) ? 4 : 0)), (Keys)virtualKey);
        field.Text = shortcuts[field].ToString();
        e.Handled = true;
    }

    private void Apply(object sender, RoutedEventArgs e)
    {
        if (!Path.IsPathFullyQualified(Folder.Text.Trim()))
        {
            SelectPage(3);
            Folder.Focus();
            ShowFeedback("저장 폴더의 전체 경로를 입력하세요.", true);
            return;
        }
        try
        {
            CaptureOutput.GetFileName(FileNamePattern.Text, (ImageType)FormatBox.SelectedIndex, DateTimeOffset.Now);
        }
        catch (FormatException ex)
        {
            SelectPage(3);
            FileNamePattern.Focus();
            ShowFeedback(ex.Message, true);
            return;
        }

        var updated = new Settings
        {
            Notify = Notifications.IsChecked == true,
            PlayScreenSound = ScreenSound.IsChecked == true,
            PlayWindowSound = WindowSound.IsChecked == true,
            PlayRegionSound = RegionSound.IsChecked == true,
            AutoSave = AutoSave.IsChecked == true,
            DimRegionBackground = DimRegion.IsChecked == true,
            AutoCopy = AutoCopy.IsChecked == true,
            SaveFolder = Folder.Text.Trim(),
            FileNamePattern = string.IsNullOrWhiteSpace(FileNamePattern.Text) ? null : FileNamePattern.Text,
            Format = (ImageType)FormatBox.SelectedIndex,
            Quality = (int)Quality.Value,
            WebPLossless = Lossless.IsChecked == true,
            Delay = Delays[DelayBox.SelectedIndex],
            SolidBackground = BackgroundBox.SelectedIndex == 1,
            Background = System.Drawing.ColorTranslator.ToHtml(backgroundColor),
            Shadow = Shadow.IsChecked == true,
            ScreenKey = shortcuts[ScreenKey],
            WindowKey = shortcuts[WindowKey],
            RegionKey = shortcuts[RegionKey]
        };
        string? error = save(updated, Startup.IsChecked == true);
        ShowFeedback(error ?? "설정을 저장했습니다.", error is not null);
    }

    private void ShowFeedback(string message, bool error)
    {
        Feedback.Text = message;
        Feedback.Foreground = error ? System.Windows.Media.Brushes.Firebrick : (WpfBrush)FindResource("Accent");
        Feedback.ToolTip = message;
    }
}
