using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace DataGateNetLens.Installer;

public partial class MainWindow : Window
{
    private enum Step
    {
        Welcome,
        Policy,
        Path,
        Uninstall,
        Progress,
        Finish,
    }

    private readonly string? _installed = WindowsSetup.InstalledFolder();
    private Step _step;
    private bool _uninstalling;
    private bool _busy;
    private bool _succeeded;

    public MainWindow(bool uninstall)
    {
        InitializeComponent();

        InstallerText.Language = WindowsSetup.InstalledLanguage() ?? InstallerText.Language;
        ApplyLanguage();

        PathTextBox.Text = _installed ?? WindowsSetup.DefaultFolder;
        // Moving an installation would leave the old copy behind, so an update stays in place.
        PathTextBox.IsReadOnly = _installed is not null;
        BrowseButton.IsEnabled = _installed is null;
        InstalledTextBlock.Visibility = Visible(_installed is not null);
        (IsSystemThemeDark() ? DarkThemeRadioButton : LightThemeRadioButton).IsChecked = true;

        _uninstalling = uninstall;
        _step = uninstall ? Step.Uninstall : Step.Welcome;
        // Checking the button shows the current step with its texts.
        (InstallerText.Language == InstallerText.Russian ? RussianRadioButton : EnglishRadioButton).IsChecked = true;
        Show(_step);
    }

    private void ApplyLanguage()
    {
        foreach (var key in InstallerText.All.Keys)
            Resources[key] = InstallerText.T(key);
    }

    private void Language_Checked(object sender, RoutedEventArgs e)
    {
        InstallerText.Language = RussianRadioButton.IsChecked == true ? InstallerText.Russian : InstallerText.English;
        ApplyLanguage();

        // The texts that carry a value are not plain resources.
        PathHintTextBlock.Text = _installed is null
            ? InstallerText.T("PathHint", WindowsSetup.ProgramFiles)
            : InstallerText.T("PathUpdate");
        InstalledTextBlock.Text = _installed is null ? "" : InstallerText.T("WelcomeInstalled", _installed);
        VersionTextBlock.Text = InstallerText.T("Version", WindowsSetup.Version);
        Show(_step);
    }

    private void Show(Step step)
    {
        _step = step;
        WelcomePanel.Visibility = Visible(step == Step.Welcome);
        PolicyPanel.Visibility = Visible(step == Step.Policy);
        PathPanel.Visibility = Visible(step == Step.Path);
        UninstallPanel.Visibility = Visible(step == Step.Uninstall);
        ProgressPanel.Visibility = Visible(step == Step.Progress);
        FinishPanel.Visibility = Visible(step == Step.Finish);

        StepTextBlock.Text = step switch
        {
            Step.Policy => InstallerText.T("Step", 1),
            Step.Path => InstallerText.T("Step", 2),
            Step.Progress when !_uninstalling => InstallerText.T("Step", 3),
            Step.Finish when !_uninstalling => InstallerText.T("Step", 4),
            _ => InstallerText.T(_uninstalling ? "StepUninstall" : "StepInstall"),
        };
        // The language cannot change while the log is being written.
        EnglishRadioButton.IsEnabled = RussianRadioButton.IsEnabled = !_busy;
        BackButton.Visibility = Visible(step is Step.Policy or Step.Path);
        CancelButton.Visibility = Visible(step != Step.Finish);
        UninstallButton.Visibility = Visible(step == Step.Welcome && _installed is not null);
        NextButton.Content = step switch
        {
            Step.Path => InstallerText.T(_installed is null ? "Install" : "Update"),
            Step.Uninstall => InstallerText.T("Uninstall"),
            Step.Finish => InstallerText.T("Finish"),
            Step.Progress when !_busy && !_succeeded => InstallerText.T("Retry"),
            _ => InstallerText.T("Next"),
        };
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        if (NextButton is null)
            return;

        NextButton.IsEnabled = !_busy && _step switch
        {
            Step.Policy => PolicyCheckBox.IsChecked == true,
            Step.Path => !string.IsNullOrWhiteSpace(PathTextBox.Text),
            _ => true,
        };
        CancelButton.IsEnabled = !_busy;
        CloseButton.IsEnabled = !_busy;
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        switch (_step)
        {
            case Step.Welcome:
                Show(Step.Policy);
                break;
            case Step.Policy:
                Show(Step.Path);
                break;
            case Step.Path:
                try
                {
                    Deployment.ValidateTarget(PathTextBox.Text, WindowsSetup.ProgramFiles);
                }
                catch (InvalidOperationException ex)
                {
                    MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var installed = WindowsSetup.InstalledVersion();
                if (Deployment.IsDowngrade(installed, WindowsSetup.Version)
                    && MessageBox.Show(this, InstallerText.T("Downgrade", installed!, WindowsSetup.Version), Title,
                        MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;

                await RunAsync();
                break;
            case Step.Uninstall:
                await RunAsync();
                break;
            case Step.Progress when _succeeded:
                Show(Step.Finish);
                break;
            case Step.Progress:
                await RunAsync();
                break;
            case Step.Finish:
                if (!_uninstalling && LaunchCheckBox.IsChecked == true)
                    Launch();
                Close();
                break;
        }
    }

    private async Task RunAsync()
    {
        var options = new InstallOptions(PathTextBox.Text, StartMenuCheckBox.IsChecked == true,
            DesktopCheckBox.IsChecked == true, AutostartCheckBox.IsChecked == true);
        var removeData = RemoveDataCheckBox.IsChecked == true;

        _busy = true;
        _succeeded = false;
        LogTextBox.Clear();
        ProgressBar.Value = 0;
        ProgressBar.IsIndeterminate = _uninstalling;
        ProgressTitleTextBlock.Text = InstallerText.T(_uninstalling ? "Uninstalling" : "Installing");
        Show(Step.Progress);

        var progress = new Progress<double>(value => ProgressBar.Value = Math.Max(ProgressBar.Value, value));
        void Log(string line) => Dispatcher.Invoke(() =>
        {
            LogTextBox.AppendText(line + Environment.NewLine);
            LogTextBox.ScrollToEnd();
        });

        try
        {
            await Task.Run(() =>
            {
                if (_uninstalling)
                    WindowsSetup.Uninstall(removeData, Log);
                else
                    WindowsSetup.Install(options, Log, progress);
            });
            _succeeded = true;
        }
        catch (Exception ex)
        {
            // Everything is reported in the window, the user can retry.
            Log(InstallerText.T("Error", ex.Message));
            ProgressTitleTextBlock.Text = InstallerText.T(_uninstalling ? "UninstallFailed" : "InstallFailed");
        }

        _busy = false;
        ProgressBar.IsIndeterminate = false;
        if (!_succeeded)
        {
            Show(Step.Progress);
            return;
        }

        FinishTitleTextBlock.Text = InstallerText.T(_uninstalling ? "Uninstalled" : "Installed");
        FinishTextBlock.Text = InstallerText.T(_uninstalling ? "UninstalledBody" : "InstalledBody");
        LaunchCheckBox.Visibility = Visible(!_uninstalling);
        Show(Step.Finish);
    }

    private void Launch()
    {
        // Through Explorer the UI starts without the administrator rights of the installer.
        var ui = WindowsSetup.InstalledUi(Path.GetFullPath(PathTextBox.Text.Trim()));
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(explorer, $"\"{ui}\"");
    }

    private void Back_Click(object sender, RoutedEventArgs e) =>
        Show(_step == Step.Path ? Step.Policy : Step.Welcome);

    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        _uninstalling = true;
        Show(Step.Uninstall);
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = InstallerText.T("FolderDialog"), InitialDirectory = WindowsSetup.ProgramFiles };
        if (dialog.ShowDialog(this) != true)
            return;

        // Picking Program Files itself or another general folder means "install inside it".
        var picked = dialog.FolderName;
        PathTextBox.Text = Directory.EnumerateFileSystemEntries(picked).Any() && !Deployment.IsInstallation(picked)
            ? Path.Combine(picked, WindowsSetup.ProductName)
            : picked;
    }

    private void Input_Changed(object sender, RoutedEventArgs e) => UpdateButtons();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    protected override void OnClosing(CancelEventArgs e)
    {
        // Do not terminate the process halfway through deployment or removal.
        if (_busy)
            e.Cancel = true;
        base.OnClosing(e);
    }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private static bool IsSystemThemeDark() => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
        "AppsUseLightTheme", 1) is 0;

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        var dark = DarkThemeRadioButton.IsChecked == true;
        SetBrush("WindowBackgroundBrush", dark ? "#111827" : "#F5F6F8");
        SetBrush("CardBackgroundBrush", dark ? "#1F2937" : "#FFFFFF");
        SetBrush("PrimaryTextBrush", dark ? "#F3F4F6" : "#111827");
        SetBrush("SecondaryTextBrush", dark ? "#9CA3AF" : "#6B7280");
        SetBrush("BorderBrushStrong", dark ? "#374151" : "#D1D5DB");
        SetBrush("AccentBrush", dark ? "#3B82F6" : "#2563EB");
        SetBrush("AccentBrushHover", dark ? "#2563EB" : "#1D4ED8");
    }

    private void SetBrush(string key, string color) =>
        Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
}
