using System.Text.RegularExpressions;
using Npgsql;
using ShipLean.AcceptanceTests.Pages.Design;
using ShipLean.AcceptanceTests.Pages.Feature;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

// SHIP-104 with Design on and design review turned off (C8): no design UI shows anywhere, and the same pages show Design's own UI as before.
[TestFixture]
public class DesignReviewOffTests : DesignReviewSeededTest
{
    private static readonly string ReviewPath = DesignShell.MockupPath("SHIP", "SHIP-104") + "?file=review.html";

    [OneTimeSetUp]
    public async Task TurnReviewOff()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE project SET design_review_enabled = false WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", SeedIds.Projects.Ship);
        await command.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task DesignReviewOff_ShouldShowNoDesignUi()
    {
        var rail = new AttachmentsRailPanel(Page);
        await new WorkItemScreen(Page).OpenAsync("SHIP", "SHIP-104");

        // The rail: Design's own marks stay, review's design group, toggle and strip do not.
        await Expect(rail.Rail).ToBeVisibleAsync();
        await Expect(rail.Rail.GetByTestId(FeatureTestIds.RailGroupMockup)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(FeatureTestIds.RailGroupDesign)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.RailDesignToggle)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.RailDesignMark)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.FeatureDesignStrip)).ToHaveCountAsync(0);

        // The attach dialog offers the screen mock-up tick for a page, not the design tick.
        await rail.DropInput.SetInputFilesAsync(new FilePayload { Name = "off-check.html", MimeType = "text/html", Buffer = "<html><body>x</body></html>"u8.ToArray() });
        await Expect(Page.GetByTestId(FeatureTestIds.DropMockupTick)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.AttachDesignTick)).ToHaveCountAsync(0);
        await Page.GetByTestId(FeatureTestIds.DropCancel).ClickAsync();
        await Expect(rail.DropOverlay).ToHaveCountAsync(0);

        // The Mock-ups list: the Feature's row shows, with no design badge, chip or counts.
        await Page.GotoAsync(DesignShell.MockupsPath("SHIP"));
        await Expect(Page.GetByTestId(DesignTestIds.MockupsPage)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.ListDesignBadge)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.ListDesignChip)).ToHaveCountAsync(0);

        // The review page falls back to the plain viewer: the mock-up frame, not the review page or its panel.
        await Page.GotoAsync(ReviewPath);
        await Expect(Page.GetByTestId(DesignTestIds.MockupFrame)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.Page)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.Panel)).ToHaveCountAsync(0);
    }
}

// SHIP-104 with design review on and no agent connection (AC 15): the review page has no Agent tab, no Send to agent and no other mention of agents.
[TestFixture]
public class NoAgentConnectionTests : DesignReviewSeededTest
{
    [Test]
    public async Task NoAgentConnection_ShouldShowNoAgentTabSendOrMention()
    {
        await Page.GotoAsync(DesignShell.MockupPath("SHIP", "SHIP-104") + "?file=review.html");

        await Expect(Page.GetByTestId(DesignReviewTestIds.Panel)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabAnswers)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabComments)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabAgent)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabAgentDot)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.AgentSend)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.AgentState)).ToHaveCountAsync(0);
        var agent = new Regex("agent", RegexOptions.IgnoreCase);
        await Expect(Page.GetByTestId(DesignReviewTestIds.Panel)).Not.ToContainTextAsync(agent);

        await Page.GetByTestId(DesignReviewTestIds.TabComments).ClickAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.BodyComments)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.Panel)).Not.ToContainTextAsync(agent);
    }
}
