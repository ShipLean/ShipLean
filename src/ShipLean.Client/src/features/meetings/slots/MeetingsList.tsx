import type { FunctionComponent } from 'react';
import type { MeetingListItemDto } from '@shiplean/core/api/meetings';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useMeetings } from '../hooks/useMeetings';
import { whenOf } from '../list/meetingWeeks';
import { filterOf, isFiltered } from '../list/meetingsQuery';
import { MeetingRow } from '../list/MeetingRow';
import { MeetingsEmpty } from '../list/MeetingsEmpty';
import { useMeetingsQuery } from '../list/useMeetingsQuery';
import { meetingsListTestIds as ids } from '../listTestIds';
import { isMeetingsDisabled } from '../meetingsErrors';
import { meetingsTestIds } from '../testIds';

export interface MeetingsListProps {
  project: ProjectDto;
}

// The project's meetings, newest first (the order the API returns) and grouped by week. Loading, error (the turned-off
// message is the page's), no meetings yet, and no match states.
export const MeetingsList: FunctionComponent<MeetingsListProps> = ({ project }) => {
  const { query, clear } = useMeetingsQuery();
  const meetings = useMeetings(project.id, filterOf(query));
  return (
    <div data-testid={meetingsTestIds.slotMeetingsList}>
      <Body
        project={project}
        meetings={meetings}
        filtered={isFiltered(query)}
        unlinked={query.unlinked === true}
        onClear={clear}
      />
    </div>
  );
};

function Body({
  project,
  meetings,
  filtered,
  unlinked,
  onClear,
}: {
  project: ProjectDto;
  meetings: ReturnType<typeof useMeetings>;
  filtered: boolean;
  unlinked: boolean;
  onClear: () => void;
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
  if (meetings.data.items.length === 0)
    return <MeetingsEmpty filtered={filtered} onClear={onClear} />;
  const whens = meetings.data.items.map((meeting) =>
    whenOf(meeting.startedAt, meeting.startedAtLabel),
  );
  return (
    <>
      <ul>
        {meetings.data.items.map((meeting: MeetingListItemDto, index) => {
          const when = whens[index];
          const heading = when !== null && when.week !== whens[index - 1]?.week ? when.week : null;
          return (
            <MeetingGroupedRow
              key={meeting.key}
              heading={heading}
              projectKey={project.key}
              meeting={meeting}
              when={when}
            />
          );
        })}
      </ul>
      <p data-testid={ids.foot} className="px-4 py-2 text-xs text-ink-muted">
        {unlinked
          ? 'The post-processing queue: meetings not linked to any work yet. Link each one from its page, or ask an agent to.'
          : 'Search covers titles and summaries. Transcripts are searched with SHIP-2340.'}
      </p>
    </>
  );
}

function MeetingGroupedRow({
  heading,
  projectKey,
  meeting,
  when,
}: {
  heading: string | null;
  projectKey: string;
  meeting: MeetingListItemDto;
  when: ReturnType<typeof whenOf>;
}) {
  return (
    <>
      {heading ? (
        <li
          data-testid={ids.week}
          className="bg-canvas px-4 py-1.5 text-[11px] font-semibold tracking-wider text-ink-muted uppercase"
        >
          {heading}
        </li>
      ) : null}
      <MeetingRow projectKey={projectKey} meeting={meeting} when={when} />
    </>
  );
}
