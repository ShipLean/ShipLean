using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.TestIds;

namespace ShipLean.AcceptanceTests.Pages.Feature;

// An attachment on its own page: a Markdown file's header, toolbar, rendered body and editor, a video's player, or an HTML page in the mock-up sandbox.
public sealed class AttachmentPage(IPage page)
{
    public ILocator Screen => page.GetByTestId(AttachmentTestIds.Screen);

    public ILocator Name => page.GetByTestId(AttachmentTestIds.Name);

    public ILocator Meta => page.GetByTestId(AttachmentTestIds.Meta);

    public ILocator WorkItem => page.GetByTestId(AttachmentTestIds.WorkItem);

    public ILocator Body => page.GetByTestId(AttachmentTestIds.Body);

    public ILocator Edit => page.GetByTestId(AttachmentTestIds.Edit);

    public ILocator EditorInput => page.GetByTestId(AttachmentTestIds.EditorInput);

    public ILocator Save => page.GetByTestId(AttachmentTestIds.Save);

    public ILocator VideoScreen => page.GetByTestId(AttachmentTestIds.VideoScreen);

    public ILocator VideoPlayer => page.GetByTestId(AttachmentTestIds.VideoPlayer);

    public ILocator VideoElement => page.GetByTestId(AttachmentTestIds.VideoElement);

    public ILocator VideoDownload => page.GetByTestId(AttachmentTestIds.VideoDownload);

    public ILocator VideoLength => page.GetByTestId(AttachmentTestIds.VideoLength);

    public ILocator HtmlScreen => page.GetByTestId(AttachmentTestIds.HtmlScreen);

    public ILocator HtmlName => page.GetByTestId(AttachmentTestIds.HtmlName);

    public ILocator HtmlDownload => page.GetByTestId(AttachmentTestIds.HtmlDownload);

    public ILocator HtmlOpenTab => page.GetByTestId(AttachmentTestIds.HtmlOpenTab);

    public ILocator HtmlFrame => page.GetByTestId(DesignTestIds.MockupFrame);

    public async Task<IFrame> HtmlContentAsync() =>
        await (await HtmlFrame.ElementHandleAsync()).ContentFrameAsync()
        ?? throw new InvalidOperationException("The HTML page's iframe has no content frame.");

    public async Task OpenVideoAsync(string projectKey, string itemKey, Guid attachmentId)
    {
        await page.GotoAsync($"{Links.WorkItem(projectKey, itemKey)}/attachments/{attachmentId}");
        await VideoScreen.WaitForAsync();
    }

    public async Task OpenAsync(string projectKey, string itemKey, Guid attachmentId)
    {
        await page.GotoAsync($"{Links.WorkItem(projectKey, itemKey)}/attachments/{attachmentId}");
        await Name.WaitForAsync();
    }
}
