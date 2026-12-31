using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ShipLean.Application.Features.Usage;
using ShipLean.Contracts;
using ShipLean.Contracts.Analytics;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.WebApi.Tests.ProjectSettings.Api;

namespace ShipLean.WebApi.Tests.Usage.Delivery;

// sprints_enabled as the host's mapper stamps it, from the project row on the clone, with a fake clock for the cache.
[TestFixture]
public class UsageSprintsPropertyTests : ApiFixture
{
    private readonly FakeTimeProvider _clock = new(TestDates.Today.AddHours(9));

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<TimeProvider>(_clock);

    private async Task<Guid> ArrangeAsync(bool sprintsEnabled)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await SetSprintsAsync(project.Id, sprintsEnabled);
        return project.Id;
    }

    private async Task SetSprintsAsync(Guid projectId, bool sprintsEnabled)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync("UPDATE project SET sprints_enabled = @sprintsEnabled WHERE id = @projectId", new { sprintsEnabled, projectId });
    }

    private Task<AnalyticsEvent> MapAsync(Guid? projectId, string name = UsageEventNames.WorkItemCreated, Dictionary<string, object>? properties = null)
    {
        var usageEvent = new UsageEvent(
            name, UsageSurface.Web, UsageActor.ForUser(SeedIds.Users.Joel), projectId, projectId is null ? 0 : 1, UsageOutcome.Ok, null, 5,
            "test:sprints", _clock.GetUtcNow(), properties ?? []);
        var target = new AnalyticsTarget(AnalyticsProvider.Umami, new Uri("https://analytics.example.com"), "site-key", "ship.example.com", false, "1.0.0", false);
        return Host.Services.GetRequiredService<UsageEventMapper>().MapAsync(usageEvent, target, CancellationToken.None);
    }

    [Test]
    public async Task Map_WhenProjectHasSprintsOff_ShouldSendTheProperty()
    {
        var projectId = await ArrangeAsync(sprintsEnabled: false);

        var mapped = await MapAsync(projectId);

        mapped.Properties[AnalyticsProps.SprintsEnabled].ShouldBe(false);
    }

    [Test]
    public async Task Map_WhenProjectHasSprintsOn_ShouldSendTheProperty()
    {
        var projectId = await ArrangeAsync(sprintsEnabled: true);

        var mapped = await MapAsync(projectId);

        mapped.Properties[AnalyticsProps.SprintsEnabled].ShouldBe(true);
    }

    [Test]
    public async Task Map_WhenTheEventHasNoProject_ShouldOmitIt()
    {
        var mapped = await MapAsync(null);

        mapped.Properties.ShouldNotContainKey(AnalyticsProps.SprintsEnabled);
    }

    [Test]
    public async Task Map_WhenTheSettingCannotBeRead_ShouldSendTheEventWithoutIt()
    {
        var mapped = await MapAsync(Guid.NewGuid());

        mapped.Properties.ShouldContainKey(AnalyticsProps.ProjectId);
        mapped.Properties.ShouldNotContainKey(AnalyticsProps.SprintsEnabled);
    }

    [TestCase(UsageEventNames.SprintsSettingChanged)]
    [TestCase(UsageEventNames.ProjectSettingsChanged)]
    [TestCase(UsageEventNames.ProjectSettingsMcpUpdateCalled)]
    public async Task Map_WhenTheEventRecordsASettingsChange_ShouldSendTheNewValue(string name)
    {
        var projectId = await ArrangeAsync(sprintsEnabled: true);
        await MapAsync(projectId);
        await SetSprintsAsync(projectId, false);

        var change = await MapAsync(projectId, name);
        var next = await MapAsync(projectId);

        change.Properties[AnalyticsProps.SprintsEnabled].ShouldBe(false);
        next.Properties[AnalyticsProps.SprintsEnabled].ShouldBe(false);
    }

    [Test]
    public async Task Map_WhenTheEventSaysItself_ShouldKeepItsValue()
    {
        var projectId = await ArrangeAsync(sprintsEnabled: true);

        var mapped = await MapAsync(projectId, UsageEventNames.ProjectCreated, new() { [UsageProps.SprintsEnabled] = false });

        mapped.Properties[AnalyticsProps.SprintsEnabled].ShouldBe(false);
    }
}
