using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Delays;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.WebApi.Tests.Delays;

// The delays over a real database. The database is shared by the class, so every test arranges its own Features.
[TestFixture]
public class FeatureDelaysReaderTests : ApiFixture
{
    private static readonly Guid Ship = SeedIds.Projects.Ship;
    private static readonly DateTimeOffset T0 = new(2026, 10, 5, 9, 0, 0, TimeSpan.Zero);

    private async Task<(Guid Id, string Key)> ItemAsync(string type, Guid? parent = null, Guid? state = null, Guid? sprint = null)
    {
        var builder = new WorkItemBuilder(Ship).WithType(type).WithCreatedAt(T0).WithCreatedBy(SeedIds.Users.Joel);
        if (parent is { } parentId)
        {
            builder.WithParent(parentId);
        }
        if (state is { } stateId)
        {
            builder.WithState(stateId);
        }
        if (sprint is { } sprintId)
        {
            builder.WithSprint(sprintId);
        }
        await using var connection = await OpenDatabaseAsync();
        var id = await builder.InsertAsync(connection);
        // The builder stamps revision 1 with now(); pin it to the creation time so the history is deterministic.
        await connection.ExecuteAsync("UPDATE revision SET changed_at = @at WHERE work_item_id = @id AND rev = 1", new { id, at = T0 });
        return (id, await connection.ExecuteScalarAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id }) ?? throw new InvalidOperationException());
    }

    // A task worked from one hour after T0 to another.
    private async Task<(Guid Id, string Key)> WorkedTaskAsync(Guid story, int fromHours, int toHours)
    {
        var task = await ItemAsync("task", story);
        await using var connection = await OpenDatabaseAsync();
        foreach (var (rev, hours, state) in new[] { (2, fromHours, SeedIds.States.Ship.TaskActive), (3, toHours, SeedIds.States.Ship.TaskInReview) })
        {
            await new RevisionBuilder(task.Id).WithRev(rev).WithChangedAt(T0.AddHours(hours)).WithChangedBy(SeedIds.Users.Joel)
                .WithChanges($$"""[{"field":"state","from":null,"to":"{{state}}"}]""").InsertAsync(connection);
        }

        return task;
    }

    private async Task<IReadOnlyList<FeatureDelays>> ReadAsync(Func<IFeatureDelays, Task<IReadOnlyList<FeatureDelays>>> read)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<IFeatureDelays>());
    }

    [Test]
    public async Task ForFeatures_WhenRead_ShouldGiveTheMergeItsUrl()
    {
        var feature = await ItemAsync("feature");
        var story = await ItemAsync("story", feature.Id);
        var first = await WorkedTaskAsync(story.Id, 0, 4);
        await WorkedTaskAsync(story.Id, 10, 14);
        var url = $"https://github.com/acme/{Guid.NewGuid():N}/pull/1";
        await using (var connection = await OpenDatabaseAsync())
        {
            foreach (var item in new[] { story.Id, first.Id })
            {
                await connection.ExecuteAsync(
                    "INSERT INTO work_item_link (id, source_id, link_type, url, title) VALUES (gen_random_uuid(), @item, 'url', @url, 'PR')", new { item, url });
            }
            await connection.ExecuteAsync(
                "INSERT INTO link_state (url_key, url, state, as_of, source, merged_at) VALUES (link_url_key(@url), @url, 'merged', @at, 'github', @at)",
                new { url, at = T0.AddHours(10) });
        }

        var delays = await ReadAsync(reads => reads.ForFeaturesAsync(Ship, [feature.Id], CancellationToken.None));

        var wait = delays.ShouldHaveSingleItem().Delays.ShouldHaveSingleItem().Waits.ShouldHaveSingleItem();
        (wait.PullRequestUrl, wait.From, wait.To).ShouldBe((url, T0.AddHours(4), T0.AddHours(10)));
        wait.ItemKeys.ShouldBe([story.Key, first.Key]);
    }

    [Test]
    public async Task ForSprint_WhenTheSprintHasTwoFeatures_ShouldReturnBoth()
    {
        var sprintId = Guid.NewGuid();
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                "INSERT INTO sprint (id, project_id, name, start_date, end_date) VALUES (@sprintId, @Ship, @name, DATE '2026-10-05', DATE '2026-10-18')",
                new { sprintId, Ship, name = $"Delays {sprintId:N}" });
        }
        var featureIds = new List<Guid>();
        foreach (var gap in new[] { 6, 8 })
        {
            var feature = await ItemAsync("feature");
            var story = await ItemAsync("story", feature.Id, sprint: sprintId);
            await WorkedTaskAsync(story.Id, 0, 4);
            await WorkedTaskAsync(story.Id, 4 + gap, 8 + gap);
            featureIds.Add(feature.Id);
        }

        var delays = await ReadAsync(reads => reads.ForSprintAsync(Ship, sprintId, CancellationToken.None));

        delays.Select(feature => (feature.FeatureId, feature.WaitingHours)).ShouldBe([(featureIds[0], 6), (featureIds[1], 8)]);
    }
}
