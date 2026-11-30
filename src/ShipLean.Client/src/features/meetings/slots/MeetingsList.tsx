import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useMeetings } from '../hooks/useMeetings';
import { filterOf, isFiltered } from '../list/meetingsQuery';
import { MeetingRow } from '../list/MeetingRow';
import { useMeetingsQuery } from '../list/useMeetingsQuery';
import { meetingsListTestIds as ids } from '../listTestIds';
import { isMeetingsDisabled } from '../meetingsErrors';
import { meetingsTestIds } from '../testIds';

export interface MeetingsListProps {
  project: ProjectDto;
}

// The project's meetings, newest first (the order the API returns). Loading, error (the turned-off message is the page's),
// and empty states; the empty one says how a meeting gets added.
export const MeetingsList: FunctionComponent<MeetingsListProps> = ({ project }) => {
  const { query } = useMeetingsQuery();
  const meetings = useMeetings(project.id, filterOf(query));
  return (
    <div data-testid={meetingsTestIds.slotMeetingsList}>
      <Body project={project} meetings={meetings} filtered={isFiltered(query)} />
    </div>
  );
};

function Body({
  project,
  meetings,
  filtered,
}: {
  project: ProjectDto;
  meetings: ReturnType<typeof useMeetings>;
  filtered: boolean;
}) {
  if (meetings.data === undefined) {
    if (!meetings.isError) {
      return (
        <p data-testid={ids.loading} className="p-4 text-ink-muted">
          Loading meetings…
        </p>
      );
    }
    return isMeetingsDisabled(meetings.error) ? null : (
      <p data-testid={ids.error} role="alert" className="p-4 text-alert">
        {meetings.error.message}
      </p>
    );
  }
  if (meetings.data.items.length === 0) {
    return (
      <p data-testid={ids.empty} className="p-4 text-ink-muted">
        {filtered
          ? 'No meetings match these filters.'
          : 'No meetings yet. Add one from your agent over MCP with the add_meeting tool; it is listed here as soon as it is saved.'}
      </p>
    );
  }
  return (
    <>
      <p data-testid={ids.total} className="px-4 pt-3 text-ink-muted">
        {meetings.data.total} {meetings.data.total === 1 ? 'meeting' : 'meetings'}
      </p>
      <ul className="mt-2">
        {meetings.data.items.map((meeting) => (
          <MeetingRow key={meeting.key} projectKey={project.key} meeting={meeting} />
        ))}
      </ul>
    </>
  );
}
