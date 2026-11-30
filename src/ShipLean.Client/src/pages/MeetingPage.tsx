import { useState } from 'react';
import { useParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { isMeetingNotFound, isMeetingsDisabled } from '../features/meetings/meetingsErrors';
import { MeetingsDisabled } from '../features/meetings/MeetingsDisabled';
import { useMeeting } from '../features/meetings/hooks/useMeeting';
import { MeetingAttachments } from '../features/meetings/slots/MeetingAttachments';
import { MeetingAttendees } from '../features/meetings/slots/MeetingAttendees';
import { MeetingDiscussion } from '../features/meetings/slots/MeetingDiscussion';
import { MeetingHeader } from '../features/meetings/slots/MeetingHeader';
import { MeetingLinksPanel } from '../features/meetings/slots/MeetingLinksPanel';
import { MeetingSummary } from '../features/meetings/slots/MeetingSummary';
import { MeetingSummaryEditor } from '../features/meetings/slots/MeetingSummaryEditor';
import { MeetingTranscript } from '../features/meetings/slots/MeetingTranscript';
import { MeetingUnlinkedBanner } from '../features/meetings/slots/MeetingUnlinkedBanner';
import { meetingsTestIds } from '../features/meetings/testIds';
import { meetingSlots } from './meetingSlots';
import { NotFoundState } from './NotFoundState';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// One meeting. The slots render whatever the load state; the page adds the turned-off message when the API refuses with
// meetings_disabled, and the not-found state for a key the project does not have.
export function MeetingPage() {
  const { meetingKey = '' } = useParams();
  return (
    <ProjectScreen routeId={pageRouteIds.meeting} testId={meetingsTestIds.meetingPage}>
      {(project) => <MeetingBody project={project} meetingKey={meetingKey} />}
    </ProjectScreen>
  );
}

function MeetingBody({ project, meetingKey }: { project: ProjectDto; meetingKey: string }) {
  const slots = meetingSlots(project, meetingKey);
  const meeting = useMeeting(meetingKey);
  // The banner's + Add link opens the Links panel's picker through this state.
  const [addLinkOpen, setAddLinkOpen] = useState(false);
  return (
    <>
      {isMeetingsDisabled(meeting.error) ? <MeetingsDisabled /> : null}
      {isMeetingNotFound(meeting.error) ? <NotFoundState /> : null}
      <MeetingHeader {...slots.meetingHeader} />
      <MeetingUnlinkedBanner {...slots.meetingUnlinked} onAddLink={() => setAddLinkOpen(true)} />
      <MeetingSummary
        {...slots.meetingSummary}
        editor={<MeetingSummaryEditor {...slots.meetingSummaryEditor} />}
      />
      <MeetingAttendees {...slots.meetingAttendees} />
      <MeetingLinksPanel
        {...slots.meetingLinksPanel}
        addOpen={addLinkOpen}
        onAddOpenChange={setAddLinkOpen}
      />
      <MeetingAttachments {...slots.meetingAttachments} />
      <MeetingTranscript {...slots.meetingTranscript} />
      <MeetingDiscussion {...slots.meetingDiscussion} />
    </>
  );
}
