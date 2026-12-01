import type { ProjectDto } from '@shiplean/core/api/projects';
import { isMeetingsDisabled } from '../features/meetings/meetingsErrors';
import { MeetingsDisabled } from '../features/meetings/MeetingsDisabled';
import { useMeetings } from '../features/meetings/hooks/useMeetings';
import { MeetingsFilters } from '../features/meetings/slots/MeetingsFilters';
import { MeetingsList } from '../features/meetings/slots/MeetingsList';
import { meetingsTestIds } from '../features/meetings/testIds';
import { meetingsSlots } from './meetingsSlots';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// The project's meetings. The slots render whatever the load state; the page adds the turned-off message when the API
// refuses with meetings_disabled (the unfiltered list is the read it asks).
export function MeetingsPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.meetings} testId={meetingsTestIds.meetingsPage}>
      {(project) => <MeetingsBody project={project} />}
    </ProjectScreen>
  );
}

function MeetingsBody({ project }: { project: ProjectDto }) {
  const { meetingsFilters, meetingsList } = meetingsSlots(project);
  const meetings = useMeetings(project.id);
  const off = isMeetingsDisabled(meetings.error);
  return (
    // The filter bar and the table run edge to edge over the page's 16px gutter (design/screens/meetings.html).
    <div className="-m-4">
      {off ? <MeetingsDisabled /> : null}
      {/* Turned off, the page is the message alone (design/screens/meetings-off.light.png); the slots stay mounted. */}
      <div hidden={off}>
        <MeetingsFilters {...meetingsFilters} />
        <MeetingsList {...meetingsList} />
      </div>
    </div>
  );
}
