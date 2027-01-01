using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShipLean.Backups.Schedule;
using ShipLean.LocalEnvironment.Hosting;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Backups.EndToEnd;

// Test hosts and local copies never run a backup on a schedule, but keep the worker so Back up now runs there.
[TestFixture]
public class BackupScheduleHostTests : ApiFixture
{
    [Test]
    public void Host_WhenTestHost_ShouldNotRunSchedule()
    {
        var hosted = Host.Services.GetServices<IHostedService>().ToList();

        hosted.OfType<BackupScheduleService>().ShouldBeEmpty();
        hosted.OfType<BackupWorker>().ShouldHaveSingleItem();
    }

    [Test]
    public async Task Host_WhenLocalProfile_ShouldNotRunSchedule()
    {
        await using var host = AppHost.Start(new AppHostOptions { ConnectionString = ConnectionString, Profile = HostProfile.Local });

        var hosted = host.Services.GetServices<IHostedService>().ToList();

        hosted.OfType<BackupScheduleService>().ShouldBeEmpty();
        hosted.OfType<BackupWorker>().ShouldHaveSingleItem();
    }
}
