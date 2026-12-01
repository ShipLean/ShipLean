using ShipLean.AcceptanceTests.Harness;
using ShipLean.TestSupport.TestIds;
using ShipLean.TestSupport.TestIds.Meetings;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// One meeting: links and attachments. The editor and the attachments section are the work item ones, so their rows and
// buttons carry the work item test ids; the slot, banner and error carry the meeting ones.
public sealed class MeetingLinksPage(IPage page)
{
    public ILocator Links => page.GetByTestId(MeetingsTestIds.SlotMeetingLinksPanel);

    public ILocator Attachments => page.GetByTestId(MeetingsTestIds.SlotMeetingAttachments);

    public ILocator LinkRows => Links.GetByTestId(WorkItemTestIds.LinkRow);

    public ILocator LinksCount => Links.GetByTestId(WorkItemTestIds.LinksCount);

    public ILocator AttachmentRows => Attachments.GetByTestId(WorkItemTestIds.Attachment);

    public ILocator AttachmentNames => Attachments.GetByTestId(WorkItemTestIds.AttachmentDownload);

    public ILocator UnlinkedBanner => page.GetByTestId(MeetingsLinksTestIds.UnlinkedBanner);

    public ILocator NotFound => page.GetByTestId(PagesTestIds.NotFound);

    // Adds a link of `type` to the work item `key` through the editor and waits for the write to answer.
    public async Task AddLinkAsync(Guid meetingId, string type, string key)
    {
        await Links.GetByTestId(WorkItemTestIds.LinkAdd).ClickAsync();
        await Links.GetByTestId(WorkItemTestIds.LinkType).SelectOptionAsync(type);
        await Links.GetByTestId(WorkItemTestIds.LinkKey).FillAsync(key);
        await page.RunAndWaitForApiAsync($"/api/work-items/{meetingId}", "PATCH",
            () => Links.GetByTestId(WorkItemTestIds.LinkSubmit).ClickAsync());
    }

    // Chooses a file and returns the POST response for the meeting's attachments.
    public Task<IResponse> AttachAsync(Guid meetingId, string name, byte[] bytes, string mimeType) =>
        page.RunAndWaitForApiAsync($"/api/work-items/{meetingId}/attachments", "POST",
            () => Attachments.GetByTestId(WorkItemTestIds.AttachmentFile)
                .SetInputFilesAsync(new FilePayload { Name = name, MimeType = mimeType, Buffer = bytes }));
}
