using System.Text.RegularExpressions;
using ShipLean.AcceptanceTests.Harness;
using ShipLean.AcceptanceTests.Pages.Feature;
using ShipLean.TestSupport;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Lanes.DesignReview;

// SHIP-2678: a design opened from its attachment address (a shared link, or the side panel of a work item) is the review, not the plain page.
[TestFixture]
public class DesignAttachmentLinkTests : DesignReviewSeededTest
{
    private static readonly string AttachmentPath = $"{Links.WorkItem("SHIP", "SHIP-104")}/attachments/{SeedIds.DesignReview.Page}";

    [Test]
    public async Task AttachmentAddress_WhenTheFileIsADesign_ShouldOpenTheReviewReadyToComment()
    {
        await Page.GotoAsync(AttachmentPath);

        await Expect(Page).ToHaveURLAsync(new Regex(@"/p/SHIP/design/mockups/SHIP-104\?file=review\.html$"));
        await Expect(Page.GetByTestId(DesignReviewTestIds.Panel)).ToBeVisibleAsync();
        await Expect(new AttachmentPage(Page).HtmlScreen).ToHaveCountAsync(0);
        var design = (await (await Page.GetByTestId(DesignReviewTestIds.Frame).ElementHandleAsync()).ContentFrameAsync())!;
        await design.WaitForFunctionAsync("() => document.getElementById('title') !== null");
        await design.Locator("#title").ClickAsync();
        await Expect(Page.GetByTestId(DesignReviewTestIds.CardInput)).ToBeVisibleAsync();
    }

    [Test]
    public async Task ReviewPage_WhenDownloadClicked_ShouldDownloadTheDesign()
    {
        await Page.GotoAsync(AttachmentPath);

        var download = await Page.RunAndWaitForDownloadAsync(() => Page.GetByTestId(DesignTestIds.MockupDownload).ClickAsync());

        download.SuggestedFilename.ShouldBe("review.html");
        (await File.ReadAllTextAsync(await download.PathAsync())).ShouldContain("data-lavish-question=\"D4\"");
    }
}
