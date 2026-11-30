import { project } from '../../workItem/ct/WorkItemFormHarness';
import { MeetingHeader } from '../slots/MeetingHeader';

// The header slot alone, for the SHIP-2400 fixture.
export function MeetingHeaderHarness() {
  return (
    <div className="p-4">
      <MeetingHeader project={project} meetingKey="SHIP-2400" />
    </div>
  );
}
