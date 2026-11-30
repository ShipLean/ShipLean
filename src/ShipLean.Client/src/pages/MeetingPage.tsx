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
import { MeetingHistory } from '../features/meetings/slots/MeetingHistory';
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
      {/* The work item form's split: a main column and a rail. On a phone both columns dissolve (contents) and the
          slots fall into reading order through `order`: summary, attendees, links, files, transcript, discussion,
          history (design/screens/meeting.html). */}
      <div
        data-testid={meetingsTestIds.split}
        className="grid grid-cols-[minmax(0,1fr)_calc(var(--rail-width)+72px)] gap-4 py-4 touch:flex touch:flex-col touch:gap-0 touch:py-0"
      >
        <div className="grid grid-cols-[minmax(0,1fr)] content-start gap-6 touch:contents">
          <div className="touch:order-1 touch:py-3">
            <MeetingSummary
              {...slots.meetingSummary}
              editor={<MeetingSummaryEditor {...slots.meetingSummaryEditor} />}
            />
          </div>
          <div className="touch:order-5 touch:py-3">
            <MeetingTranscript {...slots.meetingTranscript} />
          </div>
          <div className="touch:order-6 touch:py-3">
            <MeetingDiscussion {...slots.meetingDiscussion} />
          </div>
        </div>
        <aside
          aria-label="Attendees, links, attachments and history"
          className="grid grid-cols-[minmax(0,1fr)] content-start gap-4 touch:contents"
        >
          <div className="touch:order-2 touch:py-3">
            <MeetingAttendees {...slots.meetingAttendees} />
          </div>
          <div className="touch:order-3 touch:py-3">
            <MeetingLinksPanel
              {...slots.meetingLinksPanel}
              addOpen={addLinkOpen}
              onAddOpenChange={setAddLinkOpen}
            />
          </div>
          <div className="touch:order-4 touch:py-3">
            <MeetingAttachments {...slots.meetingAttachments} />
          </div>
          <div className="touch:order-7 touch:py-3">
            <MeetingHistory {...slots.meetingHistory} />
          </div>
        </aside>
      </div>
    </>
  );
}
