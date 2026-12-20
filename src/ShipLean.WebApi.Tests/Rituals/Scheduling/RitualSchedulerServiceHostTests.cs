using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShipLean.Application.Features.Rituals.Scheduling;
using ShipLean.LocalEnvironment.Hosting;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Rituals.Scheduling;

// The real host runs the scheduler loop on every node; test and local hosts remove it, so nothing there starts a run by itself.
[TestFixture]
public class RitualSchedulerServiceHostTests : ApiFixture
{
    [Test]
    public void Module_ShouldRegisterTheLoopAsAHostedService()
    {
        var services = new ServiceCollection();

        new RitualSchedulerServices().AddServices(services, new ConfigurationBuilder().Build());

        services.Any(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(RitualSchedulerService)).ShouldBeTrue();
    }

    [Test]
    public void Profiles_ShouldRemoveTheLoopInTestAndLocalHosts()
    {
        (HostProfiles.RemovedHostedServices(HostProfile.Test).Contains(typeof(RitualSchedulerService)), HostProfiles.RemovedHostedServices(HostProfile.Local).Contains(typeof(RitualSchedulerService)))
            .ShouldBe((true, true));
    }

    [Test]
    public void Host_ShouldNotRunTheRitualSchedulerServiceByDefault()
    {
        Host.Services.GetServices<IHostedService>().OfType<RitualSchedulerService>().ShouldBeEmpty();
    }
}
