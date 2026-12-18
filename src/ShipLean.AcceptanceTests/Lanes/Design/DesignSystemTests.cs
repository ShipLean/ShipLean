using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipLean.Contracts.TaskChanges;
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
    private readonly HidingCodeHost _host = new(new FakeCodeHost());

    protected override Action<IServiceCollection>? ConfigureTestServices => services =>
    {
        services.RemoveAll<ICodeHost>();
        services.AddSingleton<ICodeHost>(_host);
    };

    [SetUp]
    public void ShowEveryFile() => _host.ShowAll();

    // The address as Settings keeps it: a web address (a bare owner/name is read as the host "acme" and refused).
    private const string AuroraUrl = "https://github.com/" + FakeCodeHost.AuroraRepo;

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
        await Expect(pages.TierPill).ToHaveTextAsync("DS2 Reference");

        await design.NavTokens.ClickAsync();

        await Expect(pages.TokensBody).ToBeVisibleAsync();
        await Expect(pages.SourceName).ToHaveTextAsync("Aurora");
        await Expect(pages.RoleRows).ToHaveCountAsync(13);
        var background = pages.RoleRows.Filter(new() { HasTextRegex = new Regex("^background") });
        await Expect(background).ToContainTextAsync("--color-bg");
        await Expect(background.GetByTestId(DesignTestIds.SwatchLight)).ToHaveTextAsync("#f7fafc");
        await Expect(background.GetByTestId(DesignTestIds.SwatchDark)).ToHaveTextAsync("#0b1220");
    }

    [Test]
    public async Task Design_WhenACheckFails_ShouldAddItToTheBacklogAndOpenTheStory()
    {
        await SetRepositoryAsync(AuroraUrl);
        _host.Hide("design/screens/");
        var pages = new DesignSystemPages(Page);

        await Page.GotoAsync(DesignShell.OverviewPath("SHIP"));
        await pages.ReadNow.ClickAsync();
        await Expect(pages.OverviewBody).ToBeVisibleAsync();

        // A manifest that names a missing folder fails 1.1 as well (design D4), so the page opens on DS1: choose DS2 for 2.2.
        await Expect(pages.FailingCheck).ToHaveAttributeAsync("data-check", "1.1");
        await pages.TierButton("DS2").ClickAsync();
        await Expect(pages.FailingCheck).ToHaveCountAsync(1);
        await Expect(pages.FailingCheck).ToHaveAttributeAsync("data-check", "2.2");
        await pages.FailingCheck.GetByTestId(DesignTestIds.AddToBacklog).ClickAsync();
        await Expect(pages.StoryLink.First).ToBeVisibleAsync();
        var storyKey = (await pages.StoryLink.First.InnerTextAsync()).Split(' ')[0];
        await pages.StoryLink.First.ClickAsync();

        await Expect(Page.GetByTestId(WorkItemTestIds.Key).First).ToHaveTextAsync(storyKey);
        await Expect(Page.GetByTestId(WorkItemTestIds.Title).First).ToHaveValueAsync("Design check 2.2: Current screens");
    }

    [Test]
    public async Task Design_WhenNoRepositoryIsSet_ShouldShowTheCardAndTheWayToSettings()
    {
        await SetRepositoryAsync(null);
        var pages = new DesignSystemPages(Page);

        await Page.GotoAsync(DesignShell.OverviewPath("SHIP"));

        await Expect(pages.StateTitle).ToHaveTextAsync("No repository set");
        await pages.OpenSettings.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/p/SHIP/settings/general$"));
    }
}
