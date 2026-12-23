using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;

namespace ShipLean.WebApi.Tests.Usage.BoardFilter;

// The board's tag usage reports: POST api/projects/{id}/usage/board-tag-filtered with the level and where the filter started, and
// board-tags-displayed with the level and what the checkbox became, for a member of the project. Joel is a member of Ship and not of Part.
[TestFixture]
public class BoardTagUsageTests : ApiFixture
{
    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private static string Filtered(Guid projectId) => $"api/projects/{projectId}/usage/board-tag-filtered";

    private static string Displayed(Guid projectId) => $"api/projects/{projectId}/usage/board-tags-displayed";

    [SetUp]
    public void ClearRecordedEvents() => Recorder.Clear();

    [TestCase("features", "menu")]
    [TestCase("features", "card")]
    [TestCase("stories", "menu")]
    [TestCase("stories", "card")]
    [TestCase("epics", "menu")]
    [TestCase("epics", "card")]
    public async Task TagFiltered_WhenMember_ShouldEmitTheLevelAndWhereFrom(string level, string from)
    {
        using var response = await Api.PostJsonAsync(Filtered(SeedIds.Projects.Ship), new BoardTagFilteredDto(level, from));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var tracked = Recorder.Events.ShouldHaveSingleItem();
        tracked.Name.ShouldBe(UsageEventNames.BoardTagFiltered);
        tracked.ProjectId.ShouldBe(SeedIds.Projects.Ship);
        tracked.Surface.ShouldBe(UsageSurface.Web);
        tracked.Actor.ShouldBe(UsageActor.ForUser(SeedIds.Users.Joel));
        tracked.Properties[UsageProps.Level].ShouldBe(level);
        tracked.Properties[UsageProps.From].ShouldBe(from);
        tracked.Properties.Count.ShouldBe(2);
    }

    [TestCase("backlog", "menu", "level")]
    [TestCase("Features", "menu", "level")]
    [TestCase("", "menu", "level")]
    [TestCase("features", "Menu", "from")]
    [TestCase("features", "link", "from")]
    [TestCase("features", "", "from")]
    public async Task TagFiltered_WhenLevelOrFromIsUnknown_ShouldReturnValidationAndTrackNothing(string level, string from, string field)
    {
        using var response = await Api.PostJsonAsync(Filtered(SeedIds.Projects.Ship), new BoardTagFilteredDto(level, from));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe(field);
        Recorder.Events.ShouldBeEmpty();
    }

    [Test]
    public async Task TagFiltered_WhenNotMember_ShouldReturnNotFoundAndTrackNothing()
    {
        using var response = await Api.PostJsonAsync(Filtered(SeedIds.Projects.Part), new BoardTagFilteredDto("features", "menu"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Recorder.Events.ShouldBeEmpty();
    }

    [TestCase("features", true)]
    [TestCase("features", false)]
    [TestCase("stories", true)]
    [TestCase("stories", false)]
    [TestCase("epics", true)]
    [TestCase("epics", false)]
    public async Task TagsDisplayed_WhenMember_ShouldEmitTheLevelAndWhatTheCheckboxBecame(string level, bool shown)
    {
        using var response = await Api.PostJsonAsync(Displayed(SeedIds.Projects.Ship), new BoardTagsDisplayedDto(level, shown));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var tracked = Recorder.Events.ShouldHaveSingleItem();
        tracked.Name.ShouldBe(UsageEventNames.BoardTagsDisplayed);
        tracked.ProjectId.ShouldBe(SeedIds.Projects.Ship);
        tracked.Surface.ShouldBe(UsageSurface.Web);
        tracked.Actor.ShouldBe(UsageActor.ForUser(SeedIds.Users.Joel));
        tracked.Properties[UsageProps.Level].ShouldBe(level);
        tracked.Properties[UsageProps.Enabled].ShouldBe(shown);
        tracked.Properties.Count.ShouldBe(2);
    }

    [TestCase("backlog")]
    [TestCase("Features")]
    [TestCase("")]
    public async Task TagsDisplayed_WhenLevelIsUnknown_ShouldReturnValidationAndTrackNothing(string level)
    {
        using var response = await Api.PostJsonAsync(Displayed(SeedIds.Projects.Ship), new BoardTagsDisplayedDto(level, true));

        var error = await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.BadRequest);
        error.Code.ShouldBe(ApiErrorCodes.Validation);
        error.Field.ShouldBe("level");
        Recorder.Events.ShouldBeEmpty();
    }

    [Test]
    public async Task TagsDisplayed_WhenNotMember_ShouldReturnNotFoundAndTrackNothing()
    {
        using var response = await Api.PostJsonAsync(Displayed(SeedIds.Projects.Part), new BoardTagsDisplayedDto("features", true));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Recorder.Events.ShouldBeEmpty();
    }
}
