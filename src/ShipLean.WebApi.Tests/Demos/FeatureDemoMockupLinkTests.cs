using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.Application.Fakes.Blobs;
using ShipLean.Contracts;
using ShipLean.Contracts.Blobs;
using ShipLean.Contracts.Demos;
using ShipLean.Contracts.Design;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;
using ShipLean.TestSupport.Hosting;
using ShipLean.WebApi.Tests.ProjectSettings.Api;
using ShipLean.WebApi.Tests.Sprints.Api;

namespace ShipLean.WebApi.Tests.Demos;

// The demo link on Design › Mock-ups and on the open mock-up: only for a Feature that is listed there, and only once it has a video.
[TestFixture]
public class FeatureDemoMockupLinkTests : ApiFixture
{
    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddSingleton<IBlobStore, InMemoryBlobStore>();

    private static async Task<Guid> ProjectAsync(NpgsqlConnection database)
    {
        var project = await ArrangedProject.CreateAsync(database, (SeedIds.Users.Joel, ProjectRole.Admin));
        await ProjectDesign.SetEnabledAsync(database, project.Id, true);
        return project.Id;
    }

    private static async Task<FeatureDemoArranged> FeatureAsync(NpgsqlConnection database, Guid projectId, bool mockup, bool video)
    {
        var feature = await FeatureDemoRows.FinishedFeatureAsync(database, projectId);
        if (mockup)
        {
            await database.ExecuteAsync(
                """
                INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, screen_mockup)
                VALUES (gen_random_uuid(), @FeatureId, 'a.png', 'image/png', 10, 'ref', true)
                """,
                new { feature.FeatureId });
        }

        if (video)
        {
            await FeatureDemoRows.ReadyAsync(database, feature);
        }

        return feature;
    }

    private Task<DesignMockupsDto> ListAsync(Guid projectId) => Api.GetAsync<DesignMockupsDto>($"api/projects/{projectId}/design/mockups");

    private Task<FeatureMockupsDto> OpenAsync(FeatureDemoArranged feature)
        => Api.GetAsync<FeatureMockupsDto>($"api/projects/{feature.ProjectId}/design/mockups/{feature.FeatureKey}");

    private static FeatureDemoLinkDto Link(FeatureDemoArranged feature)
        => new($"/p/{feature.FeatureKey.Split('-')[0]}/items/{feature.FeatureKey}/demo", "4:12");

    [Test]
    public async Task Mockups_WhenFeatureHasADemo_ShouldCarryItsLinkAndLength()
    {
        await using var database = await OpenDatabaseAsync();
        var projectId = await ProjectAsync(database);
        var filmed = await FeatureAsync(database, projectId, mockup: true, video: true);
        var bare = await FeatureAsync(database, projectId, mockup: true, video: false);

        var list = await ListAsync(projectId);

        list.Features.Single(f => f.Key == filmed.FeatureKey).Demo.ShouldBe(Link(filmed));
        list.Features.Single(f => f.Key == bare.FeatureKey).Demo.ShouldBeNull();
    }

    [Test]
    public async Task OpenMockup_WhenFeatureHasADemo_ShouldCarryItsLinkAndLength()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureAsync(database, await ProjectAsync(database), mockup: true, video: true);

        var open = await OpenAsync(feature);

        open.Demo.ShouldBe(Link(feature));
    }

    [Test]
    public async Task OpenMockup_WhenFeatureHasNoMockups_ShouldAnswerAsTodayWithNoLink()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureAsync(database, await ProjectAsync(database), mockup: false, video: true);

        var open = await OpenAsync(feature);

        (open.Key, open.Pages.Count, open.Screens.Count, open.LastAddedLabel).ShouldBe((feature.FeatureKey, 0, 0, null));
        open.Demo.ShouldBeNull();
    }

    [Test]
    public async Task Mockups_WhenFeatureHasADemoAndNoMockups_ShouldNotListIt()
    {
        await using var database = await OpenDatabaseAsync();
        var projectId = await ProjectAsync(database);
        await FeatureAsync(database, projectId, mockup: false, video: true);

        var list = await ListAsync(projectId);

        list.Features.ShouldBeEmpty();
        list.Counts.All.ShouldBe(0);
    }
}
