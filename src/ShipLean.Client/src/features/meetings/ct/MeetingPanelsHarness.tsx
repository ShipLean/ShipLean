import { useState } from 'react';
import { ToastHost } from '../../../components/ToastHost';
import { project } from '../../workItem/ct/WorkItemFormHarness';
import { MeetingAttachments } from '../slots/MeetingAttachments';
import { MeetingDiscussion } from '../slots/MeetingDiscussion';
import { MeetingLinksPanel } from '../slots/MeetingLinksPanel';
import { MeetingUnlinkedBanner } from '../slots/MeetingUnlinkedBanner';

// The meeting page's Links and Attachments slots, the unlinked banner and the Discussion on their own, for a meeting key.
export function MeetingPanelsHarness({ meetingKey }: { meetingKey: string }) {
  const [addOpen, setAddOpen] = useState(false);
  return (
    <>
      <MeetingUnlinkedBanner
        project={project}
        meetingKey={meetingKey}
        onAddLink={() => setAddOpen(true)}
      />
      <MeetingLinksPanel
        project={project}
        meetingKey={meetingKey}
        addOpen={addOpen}
        onAddOpenChange={setAddOpen}
      />
      <MeetingAttachments project={project} meetingKey={meetingKey} />
      <MeetingDiscussion project={project} meetingKey={meetingKey} />
      <ToastHost />
    </>
  );
}
