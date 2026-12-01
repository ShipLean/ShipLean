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

// A section of the main column: a hairline under it (not under the last), 12px by 16px of padding. On a phone every
// section is its own band: the main ones on the surface, the rail ones on the canvas.
const mainSection =
  'border-b border-[color-mix(in_srgb,var(--color-border)_60%,transparent)] px-4 py-3 last:border-b-0 touch:bg-panel touch:px-3';
const railSection =
  'touch:border-b touch:border-[color-mix(in_srgb,var(--color-border)_60%,transparent)] touch:bg-canvas touch:px-3 touch:py-3';

// One meeting. The slots render whatever the load state; the page adds the turned-off message when the API refuses with
// meetings_disabled, and the not-found state for a key the project does not have.
export function MeetingPage() {
  const { meetingKey = '' } = useParams();
  return (
    <ProjectScreen routeId={pageRouteIds.meeting} testId={meetingsTestIds.meetingPage} fill>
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
      {/* The header bar runs edge to edge over the page's 16px gutter, with a border under it (design/screens/meeting.html .mh). */}
      <div className="-mx-4 -mt-4 border-b border-edge bg-panel px-4 pt-3 pb-3">
        <MeetingHeader {...slots.meetingHeader} />
      </div>
      <MeetingUnlinkedBanner {...slots.meetingUnlinked} onAddLink={() => setAddLinkOpen(true)} />
      {/* The work item form's split: a main column and a rail, full width with a border between them. It fills what is
          left of the window below the header, so the rail's border runs to the bottom, and each column scrolls on its
          own (the mock-up's .split > .scroll and .rail). On a phone the page flows and both columns dissolve (contents) and the slots fall into reading order through `order`: summary, attendees,
          links, files, transcript, discussion, history (design/screens/meeting.html). */}
      <div
        data-testid={meetingsTestIds.split}
        className="-mx-4 -mb-4 grid min-h-0 flex-1 grid-cols-[minmax(0,1fr)_calc(var(--rail-width)+72px)] grid-rows-[minmax(0,1fr)] touch:flex touch:flex-none touch:flex-col"
      >
        <div className="grid min-h-0 grid-cols-[minmax(0,1fr)] content-start overflow-auto border-r border-edge bg-panel touch:contents">
          <div className={`${mainSection} touch:order-1`}>
            <MeetingSummary
              {...slots.meetingSummary}
              editor={({ editing, close }) => (
                <MeetingSummaryEditor
                  {...slots.meetingSummaryEditor}
                  editing={editing}
                  onClose={close}
                />
              )}
            />
          </div>
          <div className={`${mainSection} touch:order-5`}>
            <MeetingTranscript {...slots.meetingTranscript} />
          </div>
          <div className={`${mainSection} touch:order-6`}>
            <MeetingDiscussion {...slots.meetingDiscussion} />
          </div>
        </div>
        <aside
          aria-label="Attendees, links, attachments and history"
          className="grid min-h-0 grid-cols-[minmax(0,1fr)] content-start gap-4 overflow-auto bg-canvas px-4 py-3 touch:contents"
        >
          <div className={`${railSection} touch:order-2`}>
            <MeetingAttendees {...slots.meetingAttendees} />
          </div>
          <div className={`${railSection} touch:order-3`}>
            <MeetingLinksPanel
              {...slots.meetingLinksPanel}
              addOpen={addLinkOpen}
              onAddOpenChange={setAddLinkOpen}
            />
          </div>
          <div className={`${railSection} touch:order-4`}>
            <MeetingAttachments {...slots.meetingAttachments} />
          </div>
          <div className={`${railSection} touch:order-7`}>
            <MeetingHistory {...slots.meetingHistory} />
          </div>
        </aside>
      </div>
    </>
  );
}
