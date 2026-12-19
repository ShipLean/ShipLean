using System.Text;
using System.Text.Json.Nodes;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Journeys.Collaboration;
using ShipLean.AcceptanceTests.Lanes.DesignReview;
using ShipLean.AcceptanceTests.Pages.Feature;
using ShipLean.AcceptanceTests.Pages.WorkItem;
using ShipLean.LocalEnvironment.Blobs;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Journeys.DesignReview;

// What people do in a design review, on the real served frame and the real seed: SHIP-104's review.html with its forms D4, D5 and Q2. The
// design's own parts are the seed's ids (it carries no test ids), so they are picked by id inside its frame; every ShipLean element is picked by test id.
[TestFixture]
public class PeopleJourneyTests : DesignReviewSeededTest
{
    private static string ReviewPath(string file) => $"/p/SHIP/design/mockups/SHIP-104?file={file}";

    private static readonly Dictionary<string, string> ClientHeaders = new() { ["X-ShipLean-Client"] = "design-review-people-journey" };

    [Test]
    public async Task Journey_MarkAnswerAndComment()
    {
        var journeyPage = SeedAttachmentBlobs.Contents[SeedAttachmentBlobs.ReviewDesignKey];
        var added = await UploadAsync(Page, "journey.html", journeyPage, design: false);
        await Page.GotoAsync(Links.WorkItem("SHIP", "SHIP-104"));
        var rail = new AttachmentsRailPanel(Page);
        var row = rail.Items.Filter(new LocatorFilterOptions { HasText = "journey.html" });
        var marked = await Page.RunAndWaitForApiAsync($"/api/attachments/{added}/design", "POST", () => row.GetByTestId(DesignReviewTestIds.RailDesignToggle).ClickAsync());
        marked.Ok.ShouldBeTrue();
        await Expect(row.GetByTestId(DesignReviewTestIds.RailDesignMark)).ToBeVisibleAsync();

        await Page.GotoAsync("/p/SHIP/design/mockups");
        await Expect(Page.GetByTestId(DesignReviewTestIds.ListDesignBadge).First).ToBeVisibleAsync();
        await Page.GotoAsync(ReviewPath("journey.html"));
        var frame = await FrameAsync(Page);

        await frame.Locator("#opt-lang input").CheckAsync();
        await frame.Locator("#first form button[type=submit]").ClickAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.TabAnswers)).ToHaveAttributeAsync("aria-selected", "true");
        var pending = Page.GetByTestId(DesignReviewTestIds.AnswerRow).Filter(new LocatorFilterOptions { Has = Page.GetByTestId(DesignReviewTestIds.AnswerPending) });
        await Expect(pending).ToHaveCountAsync(1);
        await Expect(pending.GetByTestId(DesignReviewTestIds.AnswerRef)).ToHaveTextAsync("D5");

        var decisions = new DecisionsPanel(Page, SeedIds.WorkItems.Ship104);
        await Page.RunAndWaitForApiAsync($"/api/work-items/{SeedIds.WorkItems.Ship104}/design/answers", "POST", () => pending.GetByTestId(DesignReviewTestIds.AnswerConfirm).ClickAsync());
        await Page.GotoAsync(Links.WorkItem("SHIP", "SHIP-104"));
        await Expect(decisions.DecisionRow(5)).ToHaveAttributeAsync("data-state", "changed");
        await Expect(decisions.Answer(5)).ToContainTextAsync("Straight to languages");

        await Page.GotoAsync(ReviewPath("journey.html"));
        await CommentOnAsync(Page, "#lede", "Is this the right lede?");
        await Page.GetByTestId(DesignReviewTestIds.TabComments).ClickAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.PinRow).Filter(new LocatorFilterOptions { HasText = "Is this the right lede?" })).ToHaveCountAsync(1);
    }

    private static async Task<Guid> UploadAsync(IPage page, string name, string html, bool design)
    {
        var response = await page.APIRequest.PostAsync($"/api/work-items/{SeedIds.WorkItems.Ship104}/attachments?design={design.ToString().ToLowerInvariant()}", new APIRequestContextOptions
        {
            Headers = ClientHeaders,
            Multipart = page.APIRequest.CreateFormData().Set("file", new FilePayload { Name = name, MimeType = "text/html", Buffer = Encoding.UTF8.GetBytes(html) }),
        });
        response.Ok.ShouldBeTrue(await response.TextAsync());
        return JsonNode.Parse(await response.TextAsync())!["id"]!.GetValue<Guid>();
    }

    // The review frame, once the design in it has rendered.
    private static async Task<IFrame> FrameAsync(IPage page)
    {
        var iframe = page.GetByTestId(DesignReviewTestIds.Frame);
        await Expect(iframe).ToBeVisibleAsync();
        var frame = (await (await iframe.ElementHandleAsync()).ContentFrameAsync())!;
        await frame.WaitForFunctionAsync("() => document.getElementById('title') !== null");
        return frame;
    }

    // Clicks a part of the design the way a person does and writes the comment on the card beside it.
    private static async Task CommentOnAsync(IPage page, string partSelector, string text)
    {
        var frame = await FrameAsync(page);
#pragma warning disable AG0046 // The seeded design has no test ids: its parts are its own ids.
        await frame.Locator(partSelector).ClickAsync(new LocatorClickOptions { Position = new Position { X = 4, Y = 4 } });
#pragma warning restore AG0046
        await page.GetByTestId(DesignReviewTestIds.CardInput).FillAsync(text);
        await page.RunAndWaitForApiAsync($"/api/work-items/{SeedIds.WorkItems.Ship104}/design/comments", "POST", () => page.GetByTestId(DesignReviewTestIds.CardPost).ClickAsync());
    }
}
