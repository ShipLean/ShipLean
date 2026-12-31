using System.Net;
using ShipLean.Contracts.Errors;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Demos;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Demos;

// The Feature demo routes' door: Joel is a member of Ship and not of Part.
[TestFixture]
public class FeatureDemoApiTests : ApiFixture
{
    private static readonly Guid Ship = SeedIds.Projects.Ship;

    private static string Url(Guid projectId, string key) => $"api/projects/{projectId}/work-items/by-key/{key}/demo";

    [Test]
    public async Task FeatureDemo_WhenNotAMember_ShouldBeNotFound()
    {
        await using var database = await OpenDatabaseAsync();
        var feature = await FeatureDemoRows.FinishedFeatureAsync(database, SeedIds.Projects.Part);

        using var read = await Api.GetAsync(Url(SeedIds.Projects.Part, feature.FeatureKey));
        using var asked = await Api.PostJsonAsync(Url(SeedIds.Projects.Part, feature.FeatureKey));

        (await ApiClient.ReadApiErrorAsync(read, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ApiClient.ReadApiErrorAsync(asked, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task FeatureDemo_WhenItemIsNotAFeature_ShouldBeNotFound()
    {
        await using var database = await OpenDatabaseAsync();
        var id = await new WorkItemBuilder(Ship).WithType("story").InsertAsync(database);
        var key = await KeyAsync(database, id);

        using var read = await Api.GetAsync(Url(Ship, key));
        using var asked = await Api.PostJsonAsync(Url(Ship, key));

        (await ApiClient.ReadApiErrorAsync(read, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ApiClient.ReadApiErrorAsync(asked, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    [Test]
    public async Task RetryYouTube_WhenNotAMemberOrNotAFeature_ShouldBeNotFound()
    {
        await using var database = await OpenDatabaseAsync();
        var elsewhere = await FeatureDemoRows.FinishedFeatureAsync(database, SeedIds.Projects.Part);
        var story = await new WorkItemBuilder(Ship).WithType("story").InsertAsync(database);

        using var notMember = await Api.PostJsonAsync($"{Url(SeedIds.Projects.Part, elsewhere.FeatureKey)}/youtube/retry");
        using var notFeature = await Api.PostJsonAsync($"{Url(Ship, await KeyAsync(database, story))}/youtube/retry");

        (await ApiClient.ReadApiErrorAsync(notMember, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
        (await ApiClient.ReadApiErrorAsync(notFeature, HttpStatusCode.NotFound)).Code.ShouldBe(ApiErrorCodes.NotFound);
    }

    private static async Task<string> KeyAsync(Npgsql.NpgsqlConnection database, Guid id)
        => (await Dapper.SqlMapper.ExecuteScalarAsync<string>(database, "SELECT key FROM work_item WHERE id = @id", new { id }))!;
}
