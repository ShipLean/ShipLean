using ShipLean.TestSupport.TestIds;
using ShipLean.TestSupport.TestIds.Meetings;

namespace ShipLean.AcceptanceTests.Pages.Meetings;

// One meeting: header, summary, attendees and transcript. Slot locators, plus the c2a task's own.
public sealed class MeetingViewPage(IPage page)
{
    public ILocator Header => page.GetByTestId(MeetingsTestIds.SlotMeetingHeader);

    public ILocator Summary => page.GetByTestId(MeetingsTestIds.SlotMeetingSummary);

    public ILocator Attendees => page.GetByTestId(MeetingsTestIds.SlotMeetingAttendees);

    public ILocator Transcript => page.GetByTestId(MeetingsTestIds.SlotMeetingTranscript);

    public ILocator Title => page.GetByTestId(MeetingsViewTestIds.HeaderTitle);

    public ILocator SummaryText => page.GetByTestId(MeetingsViewTestIds.SummaryText);

    public ILocator AttendeeRows => page.GetByTestId(MeetingsViewTestIds.Attendee);

    public ILocator MatchButtons => page.GetByTestId(MeetingsViewTestIds.AttendeeMatch);

    public ILocator MatchOptions => page.GetByTestId(MeetingsViewTestIds.AttendeeOption);

    public ILocator MakeTextButtons => page.GetByTestId(MeetingsViewTestIds.AttendeeMakeText);

    public ILocator MemberAttendees => page.GetByTestId(MeetingsViewTestIds.AttendeeMember);

    public ILocator BackLink => page.GetByTestId(MeetingsViewTestIds.HeaderBack);

    public ILocator EditDetails => page.GetByTestId(MeetingsViewTestIds.HeaderEdit);

    public ILocator CopyLink => page.GetByTestId(MeetingsViewTestIds.HeaderCopy);

    public ILocator DetailsDialog => page.GetByTestId(MeetingsViewTestIds.DetailsDialog);

    public ILocator DetailsTitle => page.GetByTestId(MeetingsViewTestIds.DetailsTitle);

    public ILocator DetailsDate => page.GetByTestId(MeetingsViewTestIds.DetailsDate);

    public ILocator DetailsTime => page.GetByTestId(MeetingsViewTestIds.DetailsTime);

    public ILocator DetailsDuration => page.GetByTestId(MeetingsViewTestIds.DetailsDuration);

    public ILocator DetailsSource => page.GetByTestId(MeetingsViewTestIds.DetailsSource);

    public ILocator DetailsExternalId => page.GetByTestId(MeetingsViewTestIds.DetailsExternalId);

    public ILocator DetailsSave => page.GetByTestId(MeetingsViewTestIds.DetailsSave);

    public ILocator HeaderDate => page.GetByTestId(MeetingsViewTestIds.HeaderDate);

    public ILocator HeaderTime => page.GetByTestId(MeetingsViewTestIds.HeaderTime);

    public ILocator HeaderDuration => page.GetByTestId(MeetingsViewTestIds.HeaderDuration);

    public ILocator HeaderSource => page.GetByTestId(MeetingsViewTestIds.HeaderSource);
    public ILocator HeaderExternalLink => page.GetByTestId(MeetingsViewTestIds.HeaderExternalLink);

    public ILocator HeaderExternalId => page.GetByTestId(MeetingsViewTestIds.HeaderExternalId);
}
