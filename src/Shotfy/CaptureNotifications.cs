using System.Runtime.InteropServices;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace Shotfy;

internal static class CaptureNotifications
{
    private const string AppId = "BE0X01.Shotfy";

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    public static void SetAppId() => SetCurrentProcessExplicitAppUserModelID(AppId);

    public static bool TryShow(string message, bool error)
    {
        try
        {
            var notifier = ToastNotificationManager.CreateToastNotifier(AppId);
            if (notifier.Setting != NotificationSetting.Enabled) return false;
            notifier.Show(new ToastNotification(CreateContent(message, error)));
            return true;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    internal static XmlDocument CreateContent(string message, bool error)
    {
        var document = new XmlDocument();
        document.LoadXml("""
            <toast><visual><binding template="ToastGeneric">
                <image placement="appLogoOverride" />
                <text></text><text></text>
            </binding></visual><audio silent="true" /></toast>
            """);
        var nodes = document.GetElementsByTagName("text");
        nodes[0].InnerText = error ? "Shotfy" : "캡처 완료";
        nodes[1].InnerText = message;
        var icon = (XmlElement)document.GetElementsByTagName("image")[0];
        icon.SetAttribute("src", new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "shotfy.png")).AbsoluteUri);
        return document;
    }
}
