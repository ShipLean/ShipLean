using ShipLean.TestSupport.TestIds;
using ShipLean.TestSupport.TestIds.Meetings;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// One meeting: the transcript view and the text editors.
public sealed class MeetingEditPage(IPage page)
{
    public ILocator SummaryEditor => page.GetByTestId(MeetingsTestIds.SlotMeetingSummaryEditor);

    public ILocator TranscriptToggle => page.GetByTestId(MeetingsEditTestIds.TranscriptToggle);

    public ILocator TranscriptText => page.GetByTestId(MeetingsEditTestIds.TranscriptText);

    public ILocator TranscriptEdit => page.GetByTestId(MeetingsEditTestIds.TranscriptEdit);

    public ILocator TranscriptInput => page.GetByTestId(MeetingsEditTestIds.TranscriptInput);

    public ILocator TranscriptSave => page.GetByTestId(MeetingsEditTestIds.TranscriptSave);

    public ILocator TranscriptEditedLine => page.GetByTestId(MeetingsEditTestIds.TranscriptEditedLine);

    public ILocator WarningText => page.GetByTestId(MeetingsEditTestIds.WarningText);

    public ILocator WarningConfirm => page.GetByTestId(MeetingsEditTestIds.WarningConfirm);
}
