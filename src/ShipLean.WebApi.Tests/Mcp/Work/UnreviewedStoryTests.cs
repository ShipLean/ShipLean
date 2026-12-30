using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Usage;
using ShipLean.WebApi.Tests.Mcp.Transport;

namespace ShipLean.WebApi.Tests.Mcp.Work;

// update_progress closing a Story: it names the tasks whose newest logged review isn't approved, and closes the Story anyway.
[TestFixture]
public class UnreviewedStoryTests : McpFixture
{
    protected override bool WithProbeTools => false;

    private RecordingUsageEvents Usage => (RecordingUsageEvents)Host.Services.GetRequiredService<IUsageEvents>();

    private async Task<Guid> ArrangeAsync(Func<WorkItemBuilder, WorkItemBuilder> configure)
    {
        await using var connection = await OpenDatabaseAsync();
        return await configure(new WorkItemBuilder(SeedIds.Projects.Ship)).InsertAsync(connection);
    }

    private Task<Guid> StoryAsync(string state = "Active") => ArrangeAsync(b => b.WithType("story").WithTitle("Reviewed or not").WithStateNamed(state));

    private Task<Guid> TaskAsync(Guid story, string state = "Closed") => ArrangeAsync(b => b.WithType("task").WithTitle("Work").WithParent(story).WithStateNamed(state));

    private async Task<string> KeyOfAsync(Guid id)
    {
        await using var connection = await OpenDatabaseAsync();
        return await connection.QuerySingleAsync<string>("SELECT key FROM work_item WHERE id = @id", new { id });
    }

    // Reviews as ReviewLog writes them, a minute apart, oldest first.
    private async Task ReviewAsync(Guid task, params string[] verdicts)
    {
        await using var connection = await OpenDatabaseAsync();
        foreach (var (verdict, minute) in verdicts.Select((verdict, minute) => (verdict, minute)))
        {
            await connection.ExecuteAsync(
                "INSERT INTO review_event (id, work_item_id, verdict, by_user_id, at) VALUES (gen_random_uuid(), @task, @verdict, @user, TIMESTAMPTZ '2026-01-05 09:00Z' + @minute * INTERVAL '1 minute')",
                new { task, verdict, user = SeedIds.Users.Joel, minute });
        }
    }

    private async Task<(JsonElement Result, string Summary)> CloseAsync(Guid story, string state = "Closed")
    {
        Host.ActAs(SeedIds.Users.Joel);
        var reply = await CallToolAsync(await TokenAsync(TestUser.Joel, ReadWrite), "update_progress", $$"""{"item":"{{await KeyOfAsync(story)}}","state":"{{state}}"}""");
        reply.IsToolError().ShouldBeFalse(reply.Body);
        return (reply.Structured(), reply.Texts()[0]);
    }

    private static string?[] Unreviewed(JsonElement result) => [.. result.GetProperty("unreviewed_tasks").EnumerateArray().Select(k => k.GetString())];

    private async Task StateShouldBeAsync(Guid story, string state)
    {
        await using var connection = await OpenDatabaseAsync();
        (await connection.QuerySingleAsync<string>("SELECT s.name FROM work_item w JOIN state s ON s.id = w.state_id WHERE w.id = @story", new { story })).ShouldBe(state);
    }

    private object[] Counts(Guid project) => [.. Usage.Events.Where(e => e.Name == UsageEventNames.StoryReviewChecked && e.ProjectId == project).Select(e => e.Properties[UsageProps.Count])];

    [Test]
    public async Task UpdateProgress_WhenTasksHaveNoApprovedReview_ShouldCloseTheStoryAndNameThem()
    {
        var story = await StoryAsync();
        var bare = await TaskAsync(story);
        var rejected = await TaskAsync(story, "Active");
        await ReviewAsync(rejected, "changesRequested");

        var (result, summary) = await CloseAsync(story);

        var keys = new[] { await KeyOfAsync(bare), await KeyOfAsync(rejected) };
        Unreviewed(result).ShouldBe(keys);
        summary.ShouldBe($"{await KeyOfAsync(story)} is Closed. No approved review is logged on {keys[0]} and {keys[1]}: log one with log_review, or say in a comment why there is none.");
        await StateShouldBeAsync(story, "Closed");
        Counts(SeedIds.Projects.Ship).ShouldContain(2);
    }

    [Test]
    public async Task UpdateProgress_WhenTheNewestReviewRequestsChanges_ShouldWarn()
    {
        var story = await StoryAsync();
        var task = await TaskAsync(story);
        await ReviewAsync(task, "approved", "changesRequested");

        var (result, summary) = await CloseAsync(story);

        var key = await KeyOfAsync(task);
        Unreviewed(result).ShouldBe([key]);
        summary.ShouldContain($"No approved review is logged on {key}:");
        await StateShouldBeAsync(story, "Closed");
    }

    [Test]
    public async Task UpdateProgress_WhenEveryNewestReviewApproves_ShouldNotWarn()
    {
        var story = await StoryAsync();
        await ReviewAsync(await TaskAsync(story), "changesRequested", "approved");
        await ReviewAsync(await TaskAsync(story), "approved");

        var (result, summary) = await CloseAsync(story);

        Unreviewed(result).ShouldBeEmpty();
        summary.ShouldBe($"{await KeyOfAsync(story)} is Closed.");
        await StateShouldBeAsync(story, "Closed");
    }

    [Test]
    public async Task UpdateProgress_WhenStoryHasNoTasksOrOnlyARemovedOne_ShouldNotWarn()
    {
        var empty = await StoryAsync();
        var removedOnly = await StoryAsync();
        await TaskAsync(removedOnly, "Removed");

        foreach (var story in new[] { empty, removedOnly })
        {
            var (result, _) = await CloseAsync(story);

            Unreviewed(result).ShouldBeEmpty();
            await StateShouldBeAsync(story, "Closed");
        }
    }

    [Test]
    public async Task UpdateProgress_WhenStoryMovesBetweenCompletedStates_ShouldNotWarn()
    {
        await using (var connection = await OpenDatabaseAsync())
        {
            await connection.ExecuteAsync(
                "INSERT INTO state (id, project_id, type, name, category, sort_order) VALUES (gen_random_uuid(), @project, 'story', 'Released', 'completed', 90)",
                new { project = SeedIds.Projects.Ship });
        }
        var story = await StoryAsync("Closed");
        await TaskAsync(story);

        var (result, summary) = await CloseAsync(story, "Released");

        Unreviewed(result).ShouldBeEmpty();
        summary.ShouldNotContain("review");
        await StateShouldBeAsync(story, "Released");
    }

    [Test]
    public async Task UpdateProgress_WhenStoryWasAlreadyClosed_ShouldNotWarn()
    {
        var story = await StoryAsync("Closed");
        await TaskAsync(story);

        var (result, summary) = await CloseAsync(story);

        Unreviewed(result).ShouldBeEmpty();
        summary.ShouldNotContain("review");
        await StateShouldBeAsync(story, "Closed");
    }
}
