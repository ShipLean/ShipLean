import { ToastHost } from '../../../components/ToastHost';
import { project } from '../../workItem/ct/WorkItemFormHarness';
import { MeetingAttachments } from '../slots/MeetingAttachments';
import { MeetingLinksPanel } from '../slots/MeetingLinksPanel';

// The meeting page's Links and Attachments slots on their own, for a meeting key.
export function MeetingPanelsHarness({ meetingKey }: { meetingKey: string }) {
  return (
    <>
      <MeetingLinksPanel project={project} meetingKey={meetingKey} />
      <MeetingAttachments project={project} meetingKey={meetingKey} />
      <ToastHost />
    </>
  );
}
