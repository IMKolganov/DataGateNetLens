using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.Services;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly int[] RetentionChoices = [7, 31, 92, 366];

    private readonly ServiceClient _client;
    private readonly UserSettings _user;
    private int _reported = -1;

    public SettingsViewModel(ServiceClient client, UserSettings user) => (_client, _user) = (client, user);

    public event Action? LanguageChanged;

    public IReadOnlyList<string> Themes { get; } = [Strings.T("ThemeSystem"), Strings.T("ThemeLight"), Strings.T("ThemeDark")];
    public IReadOnlyList<string> Languages { get; } = ["English", "Русский"];

    public IReadOnlyList<string> Retentions { get; } =
        [Strings.T("Days7"), Strings.T("Days31"), Strings.T("Days92"), Strings.T("Days366")];

    public string Version { get; } = Strings.F("VersionText",
        typeof(SettingsViewModel).Assembly.GetName().Version!.ToString(3));

    [ObservableProperty] public partial int LanguageIndex { get; set; } = Strings.Language == Strings.Russian ? 1 : 0;

    partial void OnLanguageIndexChanged(int value)
    {
        var language = value == 1 ? Strings.Russian : Strings.English;
        if (value < 0 || language == Strings.Language)
            return;

        Strings.Language = language;
        LanguageSetting.Save(language);
        LanguageChanged?.Invoke();
    }

    [ObservableProperty] public partial int ThemeIndex { get; set; } = ThemeSetting.Load();

    partial void OnThemeIndexChanged(int value)
    {
        ThemeSetting.Apply(value);
        ThemeSetting.Save(value);
    }

    public bool AutostartSupported => Autostart.Supported;

    public bool StartWithSystem
    {
        get => Autostart.IsEnabled(_user);
        set
        {
            Autostart.Set(_user, value);
            OnPropertyChanged();
        }
    }

    public bool NotifyDataLimit { get => _user.NotifyDataLimit; set => Save(() => _user.NotifyDataLimit = value); }
    public bool NotifyRemoteDesktop { get => _user.NotifyRemoteDesktop; set => Save(() => _user.NotifyRemoteDesktop = value); }
    public bool NotifyNetworkSettings { get => _user.NotifyNetworkSettings; set => Save(() => _user.NotifyNetworkSettings = value); }
    public bool NotifyInternet { get => _user.NotifyInternet; set => Save(() => _user.NotifyInternet = value); }
    public bool NotifyDevicePresence { get => _user.NotifyDevicePresence; set => Save(() => _user.NotifyDevicePresence = value); }
    public bool CloseToTray { get => _user.CloseToTray; set => Save(() => _user.CloseToTray = value); }
    public bool Notifications { get => _user.Notifications; set => Save(() => _user.Notifications = value); }
    public bool NotifyFirstActivity { get => _user.NotifyFirstActivity; set => Save(() => _user.NotifyFirstActivity = value); }
    public bool NotifyAppChanged { get => _user.NotifyAppChanged; set => Save(() => _user.NotifyAppChanged = value); }
    public bool NotifyNewDevice { get => _user.NotifyNewDevice; set => Save(() => _user.NotifyNewDevice = value); }

    private void Save(Action change)
    {
        change();
        _user.Save();
        OnPropertyChanged(nameof(Notifications));
    }

    // ---------- history, kept by the service ----------

    /// <summary>-1 until the service has answered.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasService))]
    public partial int RetentionIndex { get; set; } = -1;

    public bool HasService => RetentionIndex >= 0;

    [ObservableProperty] public partial bool Confirming { get; set; }
    [ObservableProperty] public partial bool Cleared { get; set; }

    // ---------- data plan, kept by the service ----------

    private const double Gigabyte = 1L << 30;

    public IReadOnlyList<string> PlanPeriods { get; } = [Strings.T("PlanOff"), Strings.T("PlanDay"), Strings.T("PlanMonth")];

    /// <summary>0 is no limit, 1 a day, 2 a month.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlan), nameof(IsMonthly))]
    public partial int PlanIndex { get; set; }

    [ObservableProperty] public partial decimal? PlanGigabytes { get; set; } = 50;
    [ObservableProperty] public partial decimal? ResetDay { get; set; } = 1;

    public bool HasPlan => PlanIndex > 0;
    public bool IsMonthly => PlanIndex == 2;

    [RelayCommand]
    private void ApplyPlan()
    {
        var bytes = PlanIndex > 0 ? (long)((double)(PlanGigabytes ?? 0) * Gigabyte) : 0;
        var period = PlanIndex == 1 ? PlanPeriod.Day : PlanPeriod.Month;
        _client.Send(new ClientMessage(RequestKind.SetPlan, Plan: new DataPlan(period, bytes, (int)(ResetDay ?? 1))));
    }

    private void Show(DataPlan plan)
    {
        PlanIndex = plan.LimitBytes <= 0 ? 0 : plan.Period == PlanPeriod.Day ? 1 : 2;
        if (plan.LimitBytes > 0)
            PlanGigabytes = Math.Round((decimal)(plan.LimitBytes / Gigabyte), 2);
        ResetDay = plan.ResetDay;
    }

    public void Request()
    {
        Confirming = Cleared = false;
        _client.Send(new ClientMessage(RequestKind.Settings));
    }

    public void Apply(ServiceSettings settings)
    {
        var index = Array.FindIndex(RetentionChoices, days => days >= settings.RetentionDays);
        _reported = index < 0 ? RetentionChoices.Length - 1 : index;
        RetentionIndex = _reported;
        Show(settings.Plan);
    }

    public void Disconnected() => RetentionIndex = _reported = -1;

    partial void OnRetentionIndexChanged(int value)
    {
        // Showing what the service said is not a change made by the user.
        if (value < 0 || value == _reported)
            return;

        _reported = value;
        _client.Send(new ClientMessage(RequestKind.SetRetention, Days: RetentionChoices[value]));
    }

    [RelayCommand]
    private void AskClear() => (Confirming, Cleared) = (true, false);

    [RelayCommand]
    private void CancelClear() => Confirming = false;

    [RelayCommand]
    private void Clear()
    {
        _client.Send(new ClientMessage(RequestKind.ClearHistory));
        (Confirming, Cleared) = (false, true);
    }

    [RelayCommand]
    private void OpenLogs()
    {
        Directory.CreateDirectory(UserData.Folder);
        Shell.OpenFolder(UserData.Folder);
    }
}
