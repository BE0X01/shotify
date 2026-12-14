namespace Shotfy;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args is ["--probe", var path])
        {
            Probe.Run(path);
            return;
        }

        using var instance = new Mutex(true, @"Local\shotfy", out bool firstInstance);
        if (!firstInstance)
        {
            if (!args.Contains("--tray"))
                MessageBox.Show("shotfy가 트레이에서 실행 중입니다.", "shotfy", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        CaptureNotifications.SetAppId();
        using var app = new TrayApp(args.Contains("--tray"));
        Application.Run(app);
    }
}
