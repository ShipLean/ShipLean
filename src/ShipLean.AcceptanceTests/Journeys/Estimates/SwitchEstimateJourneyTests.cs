using Npgsql;
using ShipLean.AcceptanceTests.Pages.Sprints;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.Estimates;

[TestFixture]
public class SwitchEstimateJourneyTests : EstimateJourney
{
    [Test]
    public async Task Switch_WhenPointsProjectBecomesTokensAndBack_ShouldKeepItsPoints()
    {
        var story = await CreateAsync("story", "Gift wrapping");
        await ChangeAsync(story, new { points = new { value = 5 } });
        var task = await CreateAsync("task", "Pick the paper", story);
        await ChangeAsync(task, new { tags = new { value = new[] { "ctx:90k" } } });
        var pointed = await PointedItemsAsync();
        var (capacity, velocity) = await CapacityAsync();

        await SwitchAsync(SettingsTestIds.EstimateTokens, async () =>
        {
            await Expect(Page.GetByTestId(SettingsTestIds.UnitDialogTagged)).ToContainTextAsync("1 item has a ctx: tag");
            await Expect(Page.GetByTestId(SettingsTestIds.UnitDialogPointed)).ToContainTextAsync($"{pointed} items have story points");
        });

        var screen = new WorkItemScreen(Page);
        await screen.OpenAsync("SHIP", task.Key);
        await Expect(Page.GetByTestId(EstimateTestIds.FieldInput)).ToHaveValueAsync("90k");
        await Expect(screen.Tags).ToBeVisibleAsync();
        await Expect(screen.Tags).Not.ToContainTextAsync("ctx:");

        await SwitchAsync(SettingsTestIds.EstimatePoints);

        await screen.OpenAsync("SHIP", story.Key);
        await Expect(screen.Points).ToHaveValueAsync("5");
        await Expect(Page.GetByTestId(EstimateTestIds.Field)).ToHaveCountAsync(0);
        (await PointedItemsAsync()).ShouldBe(pointed);
        (await CapacityAsync()).ShouldBe((capacity, velocity));
    }

    // The capacity and velocity tiles of the current sprint.
    private async Task<(string Capacity, string Velocity)> CapacityAsync()
    {
        var sprint = SeedIds.Sprints.Sprint24;
        await Page.GotoAsync(Harness.Links.SprintCapacity("SHIP", sprint));
        var page = new CapacityPage(Page);
        var (capacity, velocity) = (page.KpiCapacity, page.KpiVelocity);
        await Expect(capacity).ToContainTextAsync(new System.Text.RegularExpressions.Regex("[1-9]"));
        await Expect(velocity).ToContainTextAsync(new System.Text.RegularExpressions.Regex("[1-9]"));
        return (await capacity.InnerTextAsync(), await velocity.InnerTextAsync());
    }

    private async Task<long> PointedItemsAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM work_item WHERE project_id = @project AND story_points IS NOT NULL", connection);
        command.Parameters.AddWithValue("project", SeedIds.Projects.Ship);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
