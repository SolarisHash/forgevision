using System.Windows;
using ForgeVision.Core;
using ForgeVision.Vision;

namespace ForgeVision.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is [] or ["--demo"])
        {
            new MainWindow(e.Args.Length == 1).Show();
            return;
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        if (e.Args is not ["--self-test"])
        {
            MessageBox.Show("ForgeVision.Desktop.exe [--demo | --self-test]", "ForgeVision");
            Shutdown(2);
            return;
        }
        try
        {
            var (screen, lots, alerts) = DemoCheck.Run();
            var inspector = new NutInspector();
            if (inspector.Inspect(Examples.Nut(false)).Decision != Decision.Accept ||
                inspector.Inspect(Examples.Nut(true)).Decision != Decision.Reject)
                throw new InvalidOperationException("OpenCV check failed.");
            CheckLayout(new MainWindow(true, checkOnly: true));
            CheckLayout(new HistoryWindow(lots));
            CheckLayout(new AnalyticsWindow(lots));
            CheckLayout(new MaintenanceWindow(screen, alerts));
            CheckLayout(new VisionWindow());
            Shutdown(0);
        }
        catch (Exception error)
        {
            MessageBox.Show(error.GetBaseException().Message, "ForgeVision • Échec du test");
            Shutdown(1);
        }
    }

    private static void CheckLayout(Window window)
    {
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Opacity = 0;
        window.Show();
        window.UpdateLayout();
        window.Close();
    }
}
