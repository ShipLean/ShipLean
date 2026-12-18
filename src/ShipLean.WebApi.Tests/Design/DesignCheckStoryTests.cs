using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Application.Features.Design;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Design;

// POST design/system/checks/{id}/story with the real story store, as Joel (admin) in a project of the test's own.
[TestFixture]
public class DesignCheckStoryTests : ApiFixture
{
    private static readonly JsonSerializerOptions Options = SprintWire.Options;

    private RecordingUsageEvents Recorder => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task<ArrangedProject> ArrangeAsync()
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(connection, project.Id, true);
        await DesignCheckStoryRows.SetRepositoryAsync(connection, project.Id, DesignCheckStoryRows.RepoUrl);
        await DesignCheckStoryRows.SaveAsync(Host.Services, project.Id, DesignSystemStatus.Ok, DesignCheckStoryRows.Reading());
        return project;
    }

    private static string Url(ArrangedProject project, string checkId) => $"api/projects/{project.Id}/design/system/checks/{checkId}/story";

    private async Task<string> PostAsync(ArrangedProject project, string checkId)
    {
        using var response = await Api.PostJsonAsync(Url(project, checkId));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<DesignCheckStoryDto>(Options))!.Key;
    }

    private async Task<int> StoryCountAsync(ArrangedProject project)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<int>("SELECT count(*)::int FROM work_item WHERE project_id = @id AND 'design-check-2.3' = ANY(tags)", new { id = project.Id });
    }

    private async Task MoveToCategoryAsync(ArrangedProject project, string key, string category)
    {
        await using var connection = await OpenDatabaseAsync();
        await connection.ExecuteAsync(
            "UPDATE work_item SET state_id = (SELECT id FROM state WHERE project_id = @id AND type = 'story' AND category = @category AND archived_at IS NULL LIMIT 1) WHERE project_id = @id AND key = @key",
            new { id = project.Id, key, category });
    }

    [Test]
    public async Task AddStory_WhenTheCheckFails_ShouldCreateTheTaggedStory()
    {
        var project = await ArrangeAsync();

        var key = await PostAsync(project, "2.3");

        await using var connection = await OpenDatabaseAsync();
        var story = await connection.QuerySingleAsync<(string Title, string Type, Guid? ParentId, Guid? SprintId, string[] Tags, string Description)>(
            "SELECT title, type, parent_id, sprint_id, tags, description FROM work_item WHERE project_id = @id AND key = @key", new { id = project.Id, key });
        (story.Title, story.Type, story.ParentId, story.SprintId).ShouldBe(("Design check 2.3: Both themes", "story", null, null));
        story.Tags.ShouldBe(["design-check-2.3"]);
        story.Description.ShouldContain("No dark picture for screens/home.png");
        story.Description.ShouldContain(DesignRules.StandardUrl);
        story.Description.ShouldContain("```");
        story.Description.ShouldContain("Check 2.3 Both themes fails");
    }

    [Test]
    public async Task AddStory_WhenAnOpenStoryExists_ShouldAnswerItsKeyAndCreateNothing()
    {
        var project = await ArrangeAsync();
        var first = await PostAsync(project, "2.3");

        var second = await PostAsync(project, "2.3");

        second.ShouldBe(first);
        (await StoryCountAsync(project)).ShouldBe(1);
    }

    [TestCase("completed")]
    [TestCase("removed")]
    public async Task AddStory_WhenTheStoryIsClosed_ShouldCreateANewOne(string category)
    {
        var project = await ArrangeAsync();
        var first = await PostAsync(project, "2.3");
        await MoveToCategoryAsync(project, first, category);

        var second = await PostAsync(project, "2.3");

        second.ShouldNotBe(first);
        (await StoryCountAsync(project)).ShouldBe(2);
    }

    [Test]
    public async Task AddStory_WhenTwoClicksAtOnce_ShouldCreateOneStory()
    {
        var project = await ArrangeAsync();

        var keys = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PostAsync(project, "2.3")));

        keys.Distinct().Count().ShouldBe(1);
        (await StoryCountAsync(project)).ShouldBe(1);
    }

    [Test]
    public async Task GetSystem_WhenAStoryIsOpen_ShouldShowItsKeyOnTheCheck()
    {
        var project = await ArrangeAsync();
        var key = await PostAsync(project, "2.3");

        var design = await Api.GetAsync<DesignSystemDto>($"api/projects/{project.Id}/design/system");

        design.System!.Tiers.SelectMany(t => t.Checks).Single(c => c.Id == "2.3").StoryKey.ShouldBe(key);
    }

    [Test]
    public async Task AddStory_WhenAPassingCheck_ShouldBeConflict()
    {
        var project = await ArrangeAsync();

        using var response = await Api.PostJsonAsync(Url(project, "1.1"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(ApiErrorCodes.Conflict);
        (await StoryCountAsync(project)).ShouldBe(0);
    }

    [Test]
    public async Task AddStory_WhenAnUnknownCheck_ShouldBeNotFound()
    {
        var project = await ArrangeAsync();

        using var response = await Api.PostJsonAsync(Url(project, "9.9"));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task AddStory_WhenClickedTwice_ShouldRecordTheEventEachTime()
    {
        var project = await ArrangeAsync();
        Recorder.Clear();

        await PostAsync(project, "2.3");
        await PostAsync(project, "2.3");

        Recorder.Events.Count(e => e.Name == UsageEventNames.DesignCheckStoryAdded).ShouldBe(2);
    }
}
