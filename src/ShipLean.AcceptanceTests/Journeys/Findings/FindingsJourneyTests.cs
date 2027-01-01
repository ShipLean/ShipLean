using System.Net;
using System.Text.Json;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.AcceptanceTests.Pages.Findings;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Hosting;
using ShipLean.TestSupport.Mcp;

namespace ShipLean.AcceptanceTests.Journeys.Findings;

// Findings from end to end: an admin turns it on for Storefront (SHIP), a browser batch and an agent batch arrive at the
// collector, the page shows them and findings_report adds them up. Each test also runs alone.
[TestFixture]
public class FindingsJourneyTests : SeededAcceptanceTest
{
    private const string App = "Notes App";

    [Test]
    [Order(1)]
    public async Task Findings_WhenAPersonAndTheirAgentUseAnApp_ShouldShowBothAndAddThemUp()
    {
        var findings = new FindingsPage(Page);
        await findings.TurnOnAsync(App);
        await findings.OpenAsync();
        await Expect(findings.Empty).ToBeVisibleAsync();

        (await FindingsSamples.SendWebAsync(BaseUrl, App)).ShouldBe(HttpStatusCode.NoContent);
        (await FindingsSamples.SendToolCallAsync(BaseUrl, App)).ShouldBe(HttpStatusCode.NoContent);

        await findings.OpenAsync();
        await Expect(findings.NameRows).ToHaveCountAsync(2);
        // Name, from, people, uses, uses before, change.
        await Expect(findings.NameRow("note.exported")).ToHaveTextAsync("note.exportedWeb1 (100%)10New");
        await Expect(findings.NameRow("create_note")).ToHaveTextAsync("create_noteMCP tool1 (100%)10New");
        // The same id on the same installation is one person, from the page and from the agent.
        await Expect(findings.Header).ToContainTextAsync("1 installation · 1 active person");
        await Expect(findings.AgentRows).ToHaveTextAsync(["Claude Code1 (100%)"]);

        var report = await ReportAsync(TestUser.Joel, "SHIP", ["note.exported", "create_note"]);
        report.IsError.ShouldBeFalse(report.Body.ToString());
        report.Body.GetProperty("app").GetString().ShouldBe(App);
        report.Body.GetProperty("active_people").GetInt32().ShouldBe(1);
        var together = report.Body.GetProperty("together");
        together.GetProperty("people").GetInt32().ShouldBe(1);
        together.GetProperty("uses").GetInt32().ShouldBe(2);
    }

    [Test]
    [Order(2)]
    public async Task Findings_WhenTurnedOff_ShouldRefuseNewEventsAndHideThePage()
    {
        const string name = "note.shared";
        var findings = new FindingsPage(Page);
        await TurnOnInDatabaseAsync(SeedIds.Projects.Ship, App);
        (await FindingsSamples.SendWebAsync(BaseUrl, App, name)).ShouldBe(HttpStatusCode.NoContent);
        await findings.OpenAsync();
        await Expect(findings.NameRow(name)).ToHaveTextAsync("note.sharedWeb1 (100%)10New");
        await Expect(findings.MenuItem).ToBeVisibleAsync();

        await findings.TurnOffAsync();

        (await FindingsSamples.SendWebAsync(BaseUrl, App, name)).ShouldBe(HttpStatusCode.NotFound);
        await findings.OpenAsync();
        await Expect(findings.Off).ToBeVisibleAsync();
        // The menu reads the project list, which may answer after the page does: Design is in it once it has.
        await Expect(new DesignShell(Page).MenuItem).ToBeVisibleAsync();
        await Expect(findings.MenuItem).ToHaveCountAsync(0);
        await Expect(findings.NameRows).ToHaveCountAsync(0);

        await findings.TurnOnAsync(App);

        // The numbers from before, without the refused batch.
        await findings.OpenAsync();
        await Expect(findings.NameRow(name)).ToHaveTextAsync("note.sharedWeb1 (100%)10New");
        await Expect(findings.MenuItem).ToBeVisibleAsync();
    }

    // Joel is a member of Storefront and the instance's admin, and not a member of Partner Portal (PART).
    [Test]
    [Order(3)]
    public async Task Findings_WhenAnotherProjectsMemberLooks_ShouldFindNothing()
    {
        const string theirApp = "Wiki App";
        const string theirName = "wiki.opened";
        var findings = new FindingsPage(Page);
        await TurnOnInDatabaseAsync(SeedIds.Projects.Ship, App);
        await TurnOnInDatabaseAsync(SeedIds.Projects.Part, theirApp);
        (await FindingsSamples.SendWebAsync(BaseUrl, App)).ShouldBe(HttpStatusCode.NoContent);
        (await FindingsSamples.SendWebAsync(BaseUrl, theirApp, theirName)).ShouldBe(HttpStatusCode.NoContent);
        // It did arrive: a member of that project reads it.
        var theirs = await ReportAsync(TestUser.Tom, "PART", [theirName]);
        theirs.IsError.ShouldBeFalse(theirs.Body.ToString());
        theirs.Body.GetProperty("together").GetProperty("uses").GetInt32().ShouldBe(1);

        var refused = await ReportAsync(TestUser.Joel, "PART", [theirName]);
        refused.IsError.ShouldBeTrue();
        refused.Body.GetProperty("error").GetProperty("code").GetString().ShouldBe("not_found");
        (await Page.APIRequest.GetAsync($"/api/projects/{SeedIds.Projects.Part}/findings")).Status.ShouldBe(404);
        await findings.OpenAsync("PART");
        await Expect(findings.NotFound).ToBeVisibleAsync();

        // Nor do their counts show up in the project Joel is in.
        await findings.OpenAsync();
        await Expect(findings.NameRow("note.exported")).ToBeVisibleAsync();
        await Expect(findings.NameRow(theirName)).ToHaveCountAsync(0);
    }

    // For a test that is about something other than the switch.
    private async Task TurnOnInDatabaseAsync(Guid projectId, string appName)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await ProjectFindings.SetEnabledAsync(connection, projectId, appName);
    }

    private async Task<(bool IsError, JsonElement Body)> ReportAsync(TestUser user, string project, string[] names)
    {
        var token = await Host.IssueAgentToken(user);
        await using var mcp = await McpTestClient.ConnectAsync(new Uri($"{BaseUrl}/mcp"), token);
        var result = await mcp.CallToolAsync("findings_report", new Dictionary<string, object?> { ["project"] = project, ["names"] = names });
        result.StructuredContent.ShouldNotBeNull();
        return (result.IsError == true, result.StructuredContent.Value);
    }
}
