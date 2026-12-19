using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts;
using ShipLean.Contracts.Design;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Design;

// GET /api/projects/{id}/design/mockups and .../{itemKey}: the seeded SHIP-104, and Features built in a project of the test's own.
[TestFixture]
public class DesignMockupsApiTests : ApiFixture
{
    private static readonly string ShipList = $"api/projects/{SeedIds.Projects.Ship}/design/mockups";

    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    // SHIP-104's seeded design review.html: the reads open its bytes to count what is left to answer.
    [OneTimeSetUp]
    public Task PutSeedAttachmentBlobs() => SeedAttachmentBlobs.PutAllAsync(Host.Services.GetRequiredService<IBlobStore>());

    private async Task<ArrangedProject> ArrangeAsync(bool designOn = true)
    {
        await using var connection = await OpenDatabaseAsync();
        var project = await ArrangedProject.CreateAsync(connection, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(connection, project.Id, designOn);
        return project;
    }

    private async Task<string> FeatureAsync(ArrangedProject project, string state, string type = "feature", params (string Name, string ContentType, bool Marked, int MinutesAgo)[] files)
    {
        await using var connection = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(project.Id).WithType(type).WithTitle($"{state} {type}").WithStateNamed(state).InsertAsync(connection);
        foreach (var file in files)
        {
            await AddFileAsync(connection, id, file.Name, file.ContentType, file.Marked, file.MinutesAgo);
        }

        return await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
    }

    private static Task AddFileAsync(NpgsqlConnection connection, Guid workItemId, string name, string contentType, bool marked, int minutesAgo, bool archived = false)
        => connection.ExecuteAsync(
            """
            INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, screen_mockup, created_at, archived_at)
            VALUES (gen_random_uuid(), @workItemId, @name, @contentType, 10, 'ref', @marked, now() - make_interval(mins => @minutesAgo), CASE WHEN @archived THEN now() END)
            """,
            new { workItemId, name, contentType, marked, minutesAgo, archived });

    private static string Url(ArrangedProject project, string? key = null) => $"api/projects/{project.Id}/design/mockups{(key is null ? "" : "/" + key)}";

    [Test]
    public async Task DesignMockups_WhenOn_ShouldListShip104AsProposedWithOneScreenAndTwoPages()
    {
        var list = await Api.GetAsync<DesignMockupsDto>(ShipList);

        var row = list.Features.ShouldHaveSingleItem();
        (row.Key, row.Label, row.ScreenCount, row.PageCount).ShouldBe(("SHIP-104", MockupLabel.Proposed, 1, 2));
        (row.Screens[0].Name, row.Screens[0].Dark is not null).ShouldBe(("dashboard-light.png", true));
        list.Counts.ShouldBe(new DesignMockupCountsDto(1, 1, 0, 0, 0));
    }

    [Test]
    public async Task DesignMockups_WhenOff_ShouldBeDesignDisabled()
    {
        var project = await ArrangeAsync(designOn: false);

        using var list = await Api.GetAsync(Url(project));
        using var feature = await Api.GetAsync(Url(project, "ZZZ-1"));

        (await ApiClient.ReadApiErrorAsync(list, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignDisabled);
        (await ApiClient.ReadApiErrorAsync(feature, HttpStatusCode.Forbidden)).Code.ShouldBe(ApiErrorCodes.DesignDisabled);
    }

    [Test]
    public async Task DesignMockups_WhenNotAMember_ShouldBeNotFound()
    {
        var project = await ArrangeAsync(designOn: false);

        using var response = await Api.ActingAs(TestUser.Priya).GetAsync(Url(project));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task DesignMockups_WhenFeaturesInEachCategory_ShouldOrderAndCountByLabel()
    {
        var project = await ArrangeAsync();
        var dropped = await FeatureAsync(project, "Removed", "feature", ("a.png", "image/png", true, 1));
        var shipped = await FeatureAsync(project, "Closed", "feature", ("a-light.png", "image/png", true, 5), ("a-dark.png", "image/png", true, 5), ("p.html", "text/html", true, 5));
        var resolved = await FeatureAsync(project, "Resolved", "feature", ("a.png", "image/png", true, 30));
        var activeNewer = await FeatureAsync(project, "Active", "feature", ("a.png", "image/png", true, 10));
        var proposedOlder = await FeatureAsync(project, "New", "feature", ("a.png", "image/png", true, 50));
        var proposedNewer = await FeatureAsync(project, "New", "feature", ("a.png", "image/png", true, 20));
        await FeatureAsync(project, "New", "feature", ("a.png", "image/png", false, 1));
        await FeatureAsync(project, "New", "story", ("a.png", "image/png", true, 1));
        var withArchived = await FeatureAsync(project, "New", "feature");
        await using (var connection = await OpenDatabaseAsync())
        {
            await AddFileAsync(connection, await connection.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @withArchived", new { withArchived }), "gone.png", "image/png", true, 1, archived: true);
        }

        var list = await Api.GetAsync<DesignMockupsDto>(Url(project));

        list.Features.Select(f => f.Key).ShouldBe([proposedNewer, proposedOlder, activeNewer, resolved, shipped, dropped]);
        list.Features.Select(f => f.Label).ShouldBe([MockupLabel.Proposed, MockupLabel.Proposed, MockupLabel.InProgress, MockupLabel.InProgress, MockupLabel.Shipped, MockupLabel.Dropped]);
        list.Counts.ShouldBe(new DesignMockupCountsDto(6, 2, 2, 1, 1));
        var shippedRow = list.Features.Single(f => f.Key == shipped);
        (shippedRow.ScreenCount, shippedRow.PageCount, shippedRow.Screens.Count).ShouldBe((1, 1, 1));
    }

    [Test]
    public async Task DesignMockups_WhenAFeatureHasADesign_ShouldListItWithItsOpenComments()
    {
        var list = await Api.GetAsync<DesignMockupsDto>(ShipList);
        var feature = await Api.GetAsync<FeatureMockupsDto>($"{ShipList}/SHIP-104");

        list.Features.Single(f => f.Key == "SHIP-104").DesignCount.ShouldBe(1);
        var design = feature.Pages.Single(p => p.Name == "review.html");
        (design.Id, design.Design, design.OpenComments).ShouldBe((SeedIds.DesignReview.Page, true, 1));
        feature.Pages.Single(p => p.Name == "dashboard.html").Design.ShouldBeFalse();
    }

    [Test]
    public async Task FeatureMockups_WhenShip104_ShouldPairLightAndDark()
    {
        var feature = await Api.GetAsync<FeatureMockupsDto>($"{ShipList}/SHIP-104");

        feature.Label.ShouldBe(MockupLabel.Proposed);
        feature.Pages.Select(p => p.Name).ShouldBe(["dashboard.html", "review.html"]);
        var screen = feature.Screens.ShouldHaveSingleItem();
        (screen.Name, screen.Light.Name, screen.Dark!.Name).ShouldBe(("dashboard-light.png", "dashboard-light.png", "dashboard-dark.png"));
        screen.Light.Url.ShouldBe($"/api/attachments/{SeedIds.Design.ScreenLight}/content");
        feature.LastAddedLabel.ShouldNotBeNull();
    }

    [Test]
    public async Task FeatureMockups_WhenKeyIsAStory_ShouldBeNotFound()
    {
        var project = await ArrangeAsync();
        var story = await FeatureAsync(project, "New", "story", ("a.png", "image/png", true, 1));

        using var response = await Api.GetAsync(Url(project, story));

        (await ApiClient.ReadApiErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task FeatureMockups_WhenNoMarkedFiles_ShouldBeEmptyWithNullLabel()
    {
        var project = await ArrangeAsync();
        var key = await FeatureAsync(project, "New", "feature", ("a.png", "image/png", false, 1));

        var feature = await Api.GetAsync<FeatureMockupsDto>(Url(project, key));

        (feature.Pages.Count, feature.Screens.Count, feature.LastAddedLabel).ShouldBe((0, 0, null));
    }

    [Test]
    public async Task FeatureMockups_WhenAFileIsArchived_ShouldLeaveItOut()
    {
        var project = await ArrangeAsync();
        var key = await FeatureAsync(project, "New", "feature", ("keep.png", "image/png", true, 2));
        await using (var connection = await OpenDatabaseAsync())
        {
            await AddFileAsync(connection, await connection.QuerySingleAsync<Guid>("SELECT id FROM work_item WHERE key = @key", new { key }), "gone.png", "image/png", true, 1, archived: true);
        }

        var feature = await Api.GetAsync<FeatureMockupsDto>(Url(project, key));

        feature.Screens.Select(s => s.Name).ShouldBe(["keep.png"]);
    }
}
