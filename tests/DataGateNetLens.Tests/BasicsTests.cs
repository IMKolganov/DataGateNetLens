using DataGateNetLens.App.Services;
using DataGateNetLens.Core;
using DataGateNetLens.Installer;
using DataGateNetLens.Platform.Windows;
using Xunit;

namespace DataGateNetLens.Tests;

public sealed class BasicsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("netlens-basics").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Notification_choices_survive_a_restart()
    {
        var path = Path.Combine(_folder, "settings.json");
        new UserSettings { NotifyAppChanged = false }.Save(path);

        var loaded = UserSettings.Load(path);

        Assert.False(loaded.Wants(LogKind.AppChanged));
        Assert.True(loaded.Wants(LogKind.NewDevice));
        loaded.Notifications = false;
        Assert.False(loaded.Wants(LogKind.NewDevice));
    }

    [Fact]
    public void A_broken_settings_file_gives_the_defaults()
    {
        var path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, "{ not json");

        Assert.True(UserSettings.Load(path).CloseToTray);
    }

    [Fact]
    public void Clearing_the_history_keeps_known_applications()
    {
        using var store = new NetLensStore(Path.Combine(_folder, "netlens.db"));
        var app = new AppIdentity("a", null);
        store.SeeApp("a", app, DateTimeOffset.Now);
        store.AddEvent(DateTimeOffset.Now, LogKind.FirstActivity, "a", "host:443", null, true);
        store.RetentionDays = 5000;

        store.ClearHistory();

        Assert.Empty(store.Events(false, null));
        Assert.False(store.SeeApp("a", app, DateTimeOffset.Now).IsNew);
        Assert.Equal(NetLensStore.MaxRetentionDays, store.RetentionDays);
    }

    [Theory]
    [InlineData("0.2.0", "0.1.0", true)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("0.1.0", "0.2.0", false)]
    [InlineData(null, "0.1.0", false)]
    public void Only_an_older_setup_counts_as_a_downgrade(string? installed, string setup, bool expected) =>
        Assert.Equal(expected, Deployment.IsDowngrade(installed, setup));

    [Fact]
    public void A_process_gone_before_it_could_be_asked_keeps_the_name_it_started_with()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var resolver = new WindowsProcessResolver();
        const int nobody = 999_999;
        resolver.Started(nobody, "short.exe");

        Assert.Equal("short", resolver.Resolve(nobody).Name);
        Assert.Equal(Environment.ProcessPath, resolver.Resolve(Environment.ProcessId).Path);
    }
}
