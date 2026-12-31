using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.Usage.Web;

// A link from an Epic or Feature page to its board. One event for the project, saying where the link was.
[TestFixture]
public class BoardLinkUsageTests : ApiFixture
{
    private static string Route(Guid projectId) => $"api/projects/{projectId}/usage/board-opened-from-item";

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    [SetUp]
    public void ClearRecordedEvents() => Recorder.Clear();

    [TestCase("epicFields")]
    [TestCase("featureFields")]
    [TestCase("featureStories")]
    [TestCase("taskBoards")]
    public async Task BoardOpenedFromItem_WhenMember_ShouldTrackWhereTheLinkWas(string from)
    {
        using var response = await Api.PostJsonAsync(Route(SeedIds.Projects.Ship), new BoardOpenedFromItemDto(from));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var tracked = Recorder.Events.ShouldHaveSingleItem();
        tracked.Name.ShouldBe(UsageEventNames.BoardOpenedFromItem);
        tracked.ProjectId.ShouldBe(SeedIds.Projects.Ship);
        tracked.Surface.ShouldBe(UsageSurface.Web);
        tracked.Actor.ShouldBe(UsageActor.ForUser(SeedIds.Users.Joel));
        tracked.Source.ShouldBe("api:ProjectUsage.BoardOpenedFromItem");
        tracked.Properties[UsageProps.From].ShouldBe(from);
    }

    [TestCase("EpicFields")]
    [TestCase("board")]
    [TestCase("")]
    public async Task BoardOpenedFromItem_WhenOriginIsUnknown_ShouldReturnValidationAndTrackNothing(string from)
    {
        using var response = await Api.PostJsonAsync(Route(SeedIds.Projects.Ship), new BoardOpenedFromItemDto(from));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("from");
        Recorder.Events.ShouldBeEmpty();
    }

    [Test]
    public async Task BoardOpenedFromItem_WhenNotMember_ShouldReturnNotFound()
    {
        using var response = await Api.PostJsonAsync(Route(SeedIds.Projects.Part), new BoardOpenedFromItemDto("epicFields"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Recorder.Events.ShouldBeEmpty();
    }
}
