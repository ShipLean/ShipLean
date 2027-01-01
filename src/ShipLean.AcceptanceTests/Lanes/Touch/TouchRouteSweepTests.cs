using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Journeys.Findings;
using ShipLean.AcceptanceTests.Lanes.Design;
using ShipLean.AcceptanceTests.Lanes.WorkItem.Side;
using ShipLean.Contracts.Usage;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.Fixtures;

namespace ShipLean.AcceptanceTests.Lanes.Touch;

// The phone route sweep (K9): every signed-in SPA route not exempt by decision, opened at 390×844 on the seed, checked
// against the touch rules; the Mock-ups routes open SHIP-104's files, so the host holds the seed blobs. Run one route with --filter "FullyQualifiedName~TouchRouteSweepTests&Name~<screenId>".
[TestFixture]
public partial class TouchRouteSweepTests : DesignSeededTest
{
    private const string AttachmentName = "touch-sweep.md";

    private Guid _markdownAttachment;

    protected override AcceptanceViewport Viewport => AcceptanceViewport.Phone;

    public static IEnumerable<string> SweptRoutes() =>
        TouchRoutes.All
            .Where(r => !r.Value.SignedOut && !TouchExemptRoutes.All.ContainsKey(r.Key))
            .Select(r => r.Key)
            .Order(StringComparer.Ordinal);

    // workItemAttachment opens a Markdown attachment that renders, uploaded the way a teammate would.
    [OneTimeSetUp]
    public async Task UploadMarkdownAttachmentAsync()
    {
        var markdown = "# Saved card design\n\nTokens stay in the vault. See [the scope](https://example.com/scope).\n";
        await WorkItemAttachments.UploadAsTomAsync(BaseUrl, SeedIds.WorkItems.Ship101, AttachmentName, Encoding.UTF8.GetBytes(markdown));
        await using var connection = new NpgsqlConnection(ConnectionString);
        _markdownAttachment = await connection.QuerySingleAsync<Guid>(
            "SELECT id FROM attachment WHERE work_item_id = @itemId AND name = @name AND archived_at IS NULL",
            new { itemId = SeedIds.WorkItems.Ship101, name = AttachmentName });
    }

    // Findings on for SHIP, with rows from two installations, so the sweep sees the filter, the names and the agents. The
    // long name and host are what a phone has least room for.
    [OneTimeSetUp]
    public async Task TurnOnFindingsAsync()
    {
        const string app = "Notes App";
        const string longHost = "a-very-long-installation-name.notes.example.com:8443";
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await ProjectFindings.SetEnabledAsync(connection, SeedIds.Projects.Ship, app);
        }

        (await FindingsSamples.SendWebAsync(BaseUrl, app, "note.exported_as_a_document_with_every_attachment")).ShouldBe(HttpStatusCode.NoContent);
        (await FindingsSamples.SendToolCallAsync(BaseUrl, app, installation: longHost)).ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCaseSource(nameof(SweptRoutes))]
    public async Task Route_WhenOpenedOnAPhone_ShouldFollowTheTouchRules(string screenId)
    {
        await TouchRoutes.CheckAsync(Page, screenId, _markdownAttachment);
    }

    public static IEnumerable<string> ExtraRoutes() => TouchRoutes.Extra.Keys.Order(StringComparer.Ordinal);

    [TestCaseSource(nameof(ExtraRoutes))]
    public async Task ExtraRoute_WhenOpenedOnAPhone_ShouldFollowTheTouchRules(string screenId)
    {
        await TouchRoutes.CheckAsync(Page, screenId, _markdownAttachment);
    }

    [Test]
    public void TouchRoutes_ShouldCoverEveryScreen()
    {
        TouchRoutes.All.Keys.ShouldBe(ScreenIds.All, ignoreOrder: true);
    }

    [Test]
    public void TouchPendingRoutes_ShouldNameKnownScreensAndAStory()
    {
        foreach (var (screenId, story) in TouchPendingRoutes.All)
        {
            ScreenIds.All.ShouldContain(screenId, $"TouchPendingRoutes lists {screenId}, which is not in ScreenIds.All");
            StoryKey().IsMatch(story).ShouldBeTrue($"TouchPendingRoutes gives {screenId} the owner '{story}', not a story key");
        }
    }

    [Test]
    public void TouchExemptRoutes_ShouldNameKnownScreensNotPendingWithAReason()
    {
        foreach (var (screenId, reason) in TouchExemptRoutes.All)
        {
            ScreenIds.All.ShouldContain(screenId, $"TouchExemptRoutes lists {screenId}, which is not in ScreenIds.All");
            TouchPendingRoutes.All.ShouldNotContainKey(screenId, $"{screenId} is both exempt and pending");
            reason.ShouldNotBeNullOrWhiteSpace($"TouchExemptRoutes gives {screenId} no reason");
        }
    }

    [GeneratedRegex(@"^SHIP-\d+$")]
    private static partial Regex StoryKey();
}
