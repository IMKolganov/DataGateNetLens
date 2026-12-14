using System.Windows;

namespace DataGateNetLens.Installer;

public partial class App : Application
{
    private Mutex? _running;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var uninstall = e.Args.Contains("--uninstall");

        if (uninstall && e.Args.Contains("--quiet"))
        {
            try
            {
                WindowsSetup.Uninstall(removeData: false, _ => { });
                Shutdown(0);
            }
            catch (Exception)
            {
                Shutdown(1);
            }

            return;
        }

        // Two setups at once would fight over the same files. The system frees the mutex when we exit.
        _running = new Mutex(true, @"Global\DataGateNetLens.Setup", out var first);
        if (!first)
        {
            MessageBox.Show(InstallerText.T("AlreadyRunning"), WindowsSetup.ProductName);
            Shutdown(1);
            return;
        }

        MainWindow = new MainWindow(uninstall);
        MainWindow.Show();
    }
}
