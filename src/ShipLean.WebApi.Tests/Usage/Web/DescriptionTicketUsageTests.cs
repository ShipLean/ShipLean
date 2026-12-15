using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.Usage.Web;

// A story or task description link opened. One event for the project, with no ticket key and no description text.
[TestFixture]
public class DescriptionTicketUsageTests : ApiFixture
{
    private static string Route(Guid projectId) => $"api/projects/{projectId}/usage/description-ticket-opened";

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [SetUp]
    public void ClearRecordedEvents() => Recorder.Clear();

    [Test]
    public async Task DescriptionTicketOpened_WhenMember_ShouldTrackTheProjectWithoutAKey()
    {
        using var response = await Api.PostJsonAsync(Route(SeedIds.Projects.Ship));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var tracked = Recorder.Events.ShouldHaveSingleItem();
        tracked.Name.ShouldBe(UsageEventNames.DescriptionTicketOpened);
        tracked.ProjectId.ShouldBe(SeedIds.Projects.Ship);
        tracked.Surface.ShouldBe(UsageSurface.Web);
        tracked.Actor.ShouldBe(UsageActor.ForUser(SeedIds.Users.Joel));
        tracked.Source.ShouldBe("api:ProjectUsage.DescriptionTicketOpened");
        tracked.Properties.ShouldBeEmpty();
    }

    [Test]
    public async Task DescriptionTicketOpened_WhenNotMember_ShouldReturnNotFound()
    {
        using var response = await Api.PostJsonAsync(Route(SeedIds.Projects.Part));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Recorder.Events.ShouldBeEmpty();
    }
}
