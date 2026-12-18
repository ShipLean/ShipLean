using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TaskChanges;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Design;

// Joel, the admin of Storefront (SHIP), reads a repository's design system over FakeCodeHost: the real reader and engine, no network.
// The hosted read loop doesn't run in the Test host profile, so each journey presses Read now or Read again. Each test sets
// the project's repository and clears any earlier reading first, so the three run in any order.
[TestFixture]
public class DesignSystemTests : SeededAcceptanceTest
{
    protected override Action<IServiceCollection>? ConfigureTestServices => services => services.AddFakeCodeHost();

    // The address as Settings keeps it: a web address (a bare owner/name is read as the host "acme" and refused).
    private const string AuroraUrl = "https://github.com/" + FakeCodeHost.AuroraRepo;

    // Aurora without its screenshots folder: check 2.2 fails (the complete Aurora has no failing check).
    private const string AuroraDraftUrl = "https://github.com/" + FakeCodeHost.AuroraDraftRepo;

    private async Task SetRepositoryAsync(string? repo)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "DELETE FROM design_system WHERE project_id = @id; UPDATE project SET repo_url = @repo WHERE id = @id",
            connection);
        command.Parameters.AddWithValue("id", SeedIds.Projects.Ship);
        command.Parameters.AddWithValue("repo", (object?)repo ?? DBNull.Value);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task Design_WhenTheRepositoryIsRead_ShouldShowItsNameTierAndColoursOnTokens()
    {
        await SetRepositoryAsync(AuroraUrl);
        var design = new DesignShell(Page);
        var pages = new DesignSystemPages(Page);

        await Page.GotoAsync(DesignShell.OverviewPath("SHIP"));
        await Expect(pages.StateCard).ToHaveAttributeAsync("data-status", "notRead");
        await pages.ReadNow.ClickAsync();

        await Expect(pages.OverviewBody).ToBeVisibleAsync();
        await Expect(pages.SourceName).ToHaveTextAsync("Aurora");
        await Expect(pages.TierPill).ToContainTextAsync("DS");

        await design.NavTokens.ClickAsync();

        await Expect(pages.TokensBody).ToBeVisibleAsync();
        await Expect(pages.SourceName).ToHaveTextAsync("Aurora");
        (await pages.RoleRows.CountAsync()).ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task Design_WhenACheckFails_ShouldAddItToTheBacklogAndOpenTheStory()
    {
        await SetRepositoryAsync(AuroraDraftUrl);
        var pages = new DesignSystemPages(Page);

        await Page.GotoAsync(DesignShell.OverviewPath("SHIP"));
        await pages.ReadNow.ClickAsync();
        await Expect(pages.OverviewBody).ToBeVisibleAsync();

        await pages.FailingCheck.First.GetByTestId(DesignTestIds.AddToBacklog).ClickAsync();
        await Expect(pages.StoryLink.First).ToBeVisibleAsync();
        var storyKey = (await pages.StoryLink.First.InnerTextAsync()).Split(' ')[0];
        await pages.StoryLink.First.ClickAsync();

        await Expect(Page.GetByTestId(WorkItemTestIds.Key).First).ToHaveTextAsync(storyKey);
    }

    [Test]
    public async Task Design_WhenNoRepositoryIsSet_ShouldShowTheCardAndTheWayToSettings()
    {
        await SetRepositoryAsync(null);
        var pages = new DesignSystemPages(Page);

        await Page.GotoAsync(DesignShell.OverviewPath("SHIP"));

        await Expect(pages.StateTitle).ToHaveTextAsync("No repository set");
        await pages.OpenSettings.ClickAsync();
        Page.Url.ShouldContain("/settings/general");
    }
}
