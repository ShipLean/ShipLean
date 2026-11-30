import { ToastHost } from '../../../components/ToastHost';
import { project } from '../../workItem/ct/WorkItemFormHarness';
import { MeetingHeader } from '../slots/MeetingHeader';

// The header slot alone, for the SHIP-2400 fixture (with the toast host Copy link answers through).
export function MeetingHeaderHarness() {
  return (
    <div className="p-4">
      <MeetingHeader project={project} meetingKey="SHIP-2400" />
      <ToastHost />
    </div>
  );
}
