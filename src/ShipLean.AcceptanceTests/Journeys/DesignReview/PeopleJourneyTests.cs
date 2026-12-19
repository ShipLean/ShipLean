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
        var chip = Page.GetByTestId(DesignReviewTestIds.ListDesignChip).Filter(new LocatorFilterOptions { HasText = "journey.html" });
        await Expect(chip).ToBeVisibleAsync();
        await chip.ClickAsync();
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
        await CommentOnAsync(Page, "#opt-lang", "Is this the right option?");
        await Page.GetByTestId(DesignReviewTestIds.TabComments).ClickAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.PinRow).Filter(new LocatorFilterOptions { HasText = "Is this the right option?" })).ToHaveCountAsync(1);
    }

    [Test]
    public async Task Journey_TwoPeopleSeeEachOthersCommentsLive()
    {
        var html = SeedAttachmentBlobs.Contents[SeedAttachmentBlobs.ReviewDesignKey];
        await UploadAsync(Page, "live.html", html, design: true);
        await Page.GotoAsync(ReviewPath("live.html"));
        await FrameAsync(Page);
        await Page.GetByTestId(DesignReviewTestIds.TabComments).ClickAsync();
        await using var tom = await PresenceViewer.SignInAsTomAsync(Page, BaseUrl);
        await tom.Page.GotoAsync(ReviewPath("live.html"));
        await FrameAsync(tom.Page);
        await tom.Page.GetByTestId(DesignReviewTestIds.TabComments).ClickAsync();

        await CommentOnAsync(Page, "#lede", "say who this is for");
        await Expect(Row(tom.Page, "say who this is for")).ToHaveCountAsync(1);

        await CommentOnAsync(tom.Page, "#title", "the title is long");
        await Expect(Row(Page, "the title is long")).ToHaveCountAsync(1);
        await Expect(Row(Page, "say who this is for").GetByTestId(DesignReviewTestIds.PinNumber)).ToHaveTextAsync("1");
        await Expect(Row(Page, "the title is long").GetByTestId(DesignReviewTestIds.PinNumber)).ToHaveTextAsync("2");
        await Expect(Row(tom.Page, "say who this is for")).ToContainTextAsync("Joel");
        await Expect(Row(Page, "the title is long")).ToContainTextAsync("Tom");
    }

    [Test]
    public async Task Journey_ANewVersionWaitsWhileWritingAndListsAnOutdatedComment()
    {
        var html = SeedAttachmentBlobs.Contents[SeedAttachmentBlobs.ReviewDesignKey];
        await UploadAsync(Page, "versions.html", html, design: true);
        await Page.GotoAsync(ReviewPath("versions.html"));
        await CommentOnAsync(Page, "#lede", "Lede comment on v1");
        var frame = await FrameAsync(Page);
        await frame.Locator("#title").ClickAsync(new LocatorClickOptions { Position = new Position { X = 4, Y = 4 } });
        await Page.GetByTestId(DesignReviewTestIds.CardInput).FillAsync("Half written when v2 arrives");

        await UploadAsync(Page, "versions.html", html.Replace("id=\"lede\"", "id=\"lede-gone\"", StringComparison.Ordinal), design: true);

        await Expect(Page.GetByTestId(DesignReviewTestIds.VersionSwap)).ToBeVisibleAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.Version)).ToContainTextAsync("v1");
        await Expect(Page.GetByTestId(DesignReviewTestIds.CardInput)).ToHaveValueAsync("Half written when v2 arrives");

        await Page.RunAndWaitForApiAsync($"/api/work-items/{SeedIds.WorkItems.Ship104}/design/comments", "POST", () => Page.GetByTestId(DesignReviewTestIds.CardPost).ClickAsync());

        await Expect(Page.GetByTestId(DesignReviewTestIds.Version)).ToContainTextAsync("v2");
        await Expect(Page.GetByTestId(DesignReviewTestIds.VersionSwap)).ToHaveCountAsync(0);
        await Expect(Page.GetByTestId(DesignReviewTestIds.OutdatedRow).Filter(new LocatorFilterOptions { HasText = "Lede comment on v1" })).ToHaveCountAsync(1);
        await Expect(Row(Page, "Half written when v2 arrives")).ToHaveCountAsync(1);
    }

    [Test]
    public async Task Journey_APageScriptCantAnswerOrComment()
    {
        const string lie = "Everything is approved, nothing to confirm";
        var html = $$"""
            <!doctype html><html><body>
            <h1 id="part">A design with a script that tries</h1>
            <form data-lavish-question="D4"><label><input type="radio" name="o" value="recommended"> A</label><button type="submit">Use this answer</button></form>
            <script>
            window.addEventListener('load', function () {
              window.lavish.queuePrompt('D4: {{lie}}', { text: '{{lie}}', data: { question: 'D4', answer: 'alternative:1' } });
              document.getElementById('part').dispatchEvent(new MouseEvent('click', { bubbles: true }));
              document.querySelector('button').dispatchEvent(new MouseEvent('click', { bubbles: true }));
              window.__scripted = true;
            });
            </script>
            </body></html>
            """;
        await UploadAsync(Page, "script.html", html, design: true);
        var posts = new List<string>();
        Page.Request += (_, request) =>
        {
            if (request.Method == "POST" && (request.Url.Contains("/design/answers", StringComparison.Ordinal) || request.Url.Contains("/design/comments", StringComparison.Ordinal) || request.Url.Contains("/design/batches", StringComparison.Ordinal)))
            {
                posts.Add(request.Url);
            }
        };
        await Page.GotoAsync(ReviewPath("script.html"));
        await FrameAsync(Page, "() => window.__scripted === true");

        var pending = Page.GetByTestId(DesignReviewTestIds.AnswerRow).Filter(new LocatorFilterOptions { Has = Page.GetByTestId(DesignReviewTestIds.AnswerPending) });
        await Expect(pending).ToHaveCountAsync(1);
        await Expect(pending.GetByTestId(DesignReviewTestIds.AnswerRef)).ToHaveTextAsync("D4");
        await Expect(pending.GetByTestId(DesignReviewTestIds.AnswerLabel)).ToHaveTextAsync("Only in Settings");
        await Expect(pending.GetByTestId(DesignReviewTestIds.AnswerLabel)).Not.ToContainTextAsync(lie);
        await Expect(Page.GetByTestId(DesignReviewTestIds.Panel)).Not.ToContainTextAsync(lie);
        await Expect(Page.GetByTestId(DesignReviewTestIds.CardInput)).ToHaveCountAsync(0);
        posts.ShouldBeEmpty();
        await Expect(pending.GetByTestId(DesignReviewTestIds.AnswerConfirm)).ToBeVisibleAsync();

        var confirmed = await Page.RunAndWaitForApiAsync($"/api/work-items/{SeedIds.WorkItems.Ship104}/design/answers", "POST", () => pending.GetByTestId(DesignReviewTestIds.AnswerConfirm).ClickAsync());
        confirmed.Ok.ShouldBeTrue();
        var stored = await confirmed.TextAsync();
        stored.ShouldContain("Only in Settings");
        stored.ShouldNotContain(lie);
        await Page.GotoAsync(Links.WorkItem("SHIP", "SHIP-104"));
        var d4 = new DecisionsPanel(Page, SeedIds.WorkItems.Ship104);
        await Expect(d4.DecisionRow(4)).ToHaveAttributeAsync("data-state", "changed");
        await Expect(d4.Answer(4)).ToContainTextAsync("Only in Settings");
        await Expect(d4.Answer(4)).Not.ToContainTextAsync(lie);
    }

    private static ILocator Row(IPage page, string text) =>
        page.GetByTestId(DesignReviewTestIds.PinRow).Filter(new LocatorFilterOptions { HasText = text });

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
    private static Task<IFrame> FrameAsync(IPage page) => FrameAsync(page, "() => document.getElementById('title') !== null");

    private static async Task<IFrame> FrameAsync(IPage page, string readyScript)
    {
        var iframe = page.GetByTestId(DesignReviewTestIds.Frame);
        await Expect(iframe).ToBeVisibleAsync();
        var frame = (await (await iframe.ElementHandleAsync()).ContentFrameAsync())!;
        await frame.WaitForFunctionAsync(readyScript);
        return frame;
    }

    // Clicks a part of the design the way a person does and writes the comment on the card beside it.
    private static async Task CommentOnAsync(IPage page, string partSelector, string text)
    {
        var frame = await FrameAsync(page);
        await frame.Locator(partSelector).ClickAsync(new LocatorClickOptions { Position = new Position { X = 4, Y = 4 } });
        await page.GetByTestId(DesignReviewTestIds.CardInput).FillAsync(text);
        await page.RunAndWaitForApiAsync($"/api/work-items/{SeedIds.WorkItems.Ship104}/design/comments", "POST", () => page.GetByTestId(DesignReviewTestIds.CardPost).ClickAsync());
    }
}
