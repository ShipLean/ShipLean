import { project } from '../../workItem/ct/WorkItemFormHarness';
import { MeetingAttendees } from '../slots/MeetingAttendees';
import { MeetingHeader } from '../slots/MeetingHeader';
import { MeetingSummary } from '../slots/MeetingSummary';

// The three view slots as the meeting page lays them out, for the SHIP-2400 fixture.
export function MeetingViewHarness() {
  const props = { project, meetingKey: 'SHIP-2400' };
  return (
    <div className="grid gap-4 p-4">
      <MeetingHeader {...props} />
      <MeetingSummary {...props} editor={() => <div data-testid="editor-stub" />} />
      <MeetingAttendees {...props} />
    </div>
  );
}
