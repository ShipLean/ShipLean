using System.Text;
using Npgsql;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Meetings;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.TestSupport;
using ShipLean.TestSupport.Builders;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.Meetings;

// The tests share one database in [Order]: the one that adds a link to SHIP-88 runs after the one that reads its seeded links.
// The meeting page's Links and Attachments: the work item editor and section bound to the meeting's key. The seeded SHIP
// meeting (SHIP-88) has one outgoing link, to the Feature SHIP-101.
[TestFixture]
public class MeetingLinksAndFilesTests : SeededAcceptanceTest
{
    [Test, Order(1)]
    public async Task Links_WhenOpenedOnTheSeededMeeting_ShouldShowItsFeatureLink()
    {
        var page = new MeetingLinksPage(Page);
        await Page.GotoAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));

        await Expect(page.LinkRows).ToHaveCountAsync(1);
        await Expect(page.LinkRows).ToContainTextAsync("SHIP-101");
        await Expect(page.UnlinkedBanner).ToHaveCountAsync(0);
    }

    [Test, Order(3)]
    public async Task Links_WhenALinkToAStoryIsAdded_ShouldSaveAndKeepItAfterReload()
    {
        var page = new MeetingLinksPage(Page);
        await Page.GotoAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));
        await Expect(page.LinkRows).ToHaveCountAsync(1);

        await page.AddLinkAsync(SeedIds.WorkItems.ShipMeeting, "related", "SHIP-147");

        await Expect(page.LinkRows).ToHaveCountAsync(2);
        await Page.ReloadAsync();
        await Expect(page.LinkRows).ToHaveCountAsync(2);
        await Expect(page.Links).ToContainTextAsync("SHIP-147");
    }

    [Test, Order(2)]
    public async Task Attachments_WhenAMarkdownFileIsAttached_ShouldReadBackAndBeRemoved()
    {
        var page = new MeetingLinksPage(Page);
        await Page.GotoAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));
        var bytes = Encoding.UTF8.GetBytes("# Notes from the call\n\n- ship it\n");
        await Expect(page.Attachments).ToBeVisibleAsync();

        var response = await page.AttachAsync(SeedIds.WorkItems.ShipMeeting, "call-notes.md", bytes, "text/markdown");

        response.Ok.ShouldBeTrue(await response.TextAsync());
        await Expect(page.AttachmentRows).ToHaveCountAsync(1);
        await Expect(page.AttachmentRows).ToContainTextAsync("call-notes.md");
        var id = await page.AttachmentRows.GetAttributeAsync("data-attachment-id");
        var download = await Page.Context.APIRequest.GetAsync($"/api/attachments/{id}/content");
        download.Ok.ShouldBeTrue();
        (await download.BodyAsync()).ShouldBe(bytes);

        await page.Attachments.GetByTestId(FeatureTestIds.RailItemRemove).ClickAsync();

        await Expect(page.AttachmentRows).ToHaveCountAsync(0);
    }

    [Test, Order(4)]
    public async Task MeetingPage_WhenTheMeetingIsRemoved_ShouldShowTheNotFoundMessage()
    {
        var page = new MeetingLinksPage(Page);
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var (_, key) = await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Removed call").Removed().InsertAsync(connection);

        await Page.GotoAsync(MeetingsShell.MeetingPath("SHIP", key));

        await Expect(page.NotFound).ToBeVisibleAsync();
        await Expect(page.AttachmentRows).ToHaveCountAsync(0);
    }

    [Test, Order(5)]
    public async Task Banner_WhenTheMeetingHasNoLinks_ShouldShowUntilTheFirstLink()
    {
        var page = new MeetingLinksPage(Page);
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var (id, key) = await new MeetingBuilder(SeedIds.Projects.Ship).WithTitle("Fresh call").WithAttendee("Matt (Contoso)").InsertAsync(connection);
        await Page.GotoAsync(MeetingsShell.MeetingPath("SHIP", key));

        await Expect(page.UnlinkedBanner).ToContainTextAsync("Not linked to any work yet.");
        await Expect(page.UnlinkedBanner).ToContainTextAsync("1 names kept as text");

        await page.AddLinkAsync(id, "related", "SHIP-147");

        await Expect(page.UnlinkedBanner).ToHaveCountAsync(0);
    }

    [Test, Order(6)]
    public async Task Links_WhenAStoryLinksToTheMeeting_ShouldShowTheStoryOnTheMeetingPageToo()
    {
        var story = new WorkItemScreen(Page);
        var storyLinks = new LinksPanel(Page);
        await story.OpenAsync("SHIP", "SHIP-144");
        await storyLinks.AddWorkItemLinkAsync("related", "SHIP-88");
        var saved = await story.SaveAsync(SeedIds.WorkItems.Ship144);
        saved.Ok.ShouldBeTrue(await saved.TextAsync());

        var page = new MeetingLinksPage(Page);
        await Page.GotoAsync(MeetingsShell.MeetingPath("SHIP", "SHIP-88"));

        await Expect(page.LinkRows.Filter(new() { HasText = "SHIP-144" })).ToHaveCountAsync(1);
        await Expect(page.LinkRows.Filter(new() { HasText = "SHIP-101" })).ToHaveCountAsync(1);
        await Expect(page.UnlinkedBanner).ToHaveCountAsync(0);
    }
}
