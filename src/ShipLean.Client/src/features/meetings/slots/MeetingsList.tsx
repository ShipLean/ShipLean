import type { FunctionComponent } from 'react';
import type { MeetingListItemDto } from '@shiplean/core/api/meetings';
import type { MemberDto, ProjectDto } from '@shiplean/core/api/projects';
import { useProjectMembers } from '../../workItem/workItemApi';
import { useMeetings } from '../hooks/useMeetings';
import { filterOf, isFiltered } from '../list/meetingsQuery';
import { MEETING_COLUMNS } from '../list/meetingColumns';
import { MeetingRow } from '../list/MeetingRow';
import { MeetingsEmpty } from '../list/MeetingsEmpty';
import { useMeetingsQuery } from '../list/useMeetingsQuery';
import { meetingsListTestIds as ids } from '../listTestIds';
import { isMeetingsDisabled } from '../meetingsErrors';
import { meetingsTestIds } from '../testIds';

export interface MeetingsListProps {
  project: ProjectDto;
}

// The project's meetings, newest first (the order the API returns) and grouped by the server's week label. Loading, error (the turned-off
// message is the page's), no meetings yet, and no match states.
export const MeetingsList: FunctionComponent<MeetingsListProps> = ({ project }) => {
  const { query, clear } = useMeetingsQuery();
  const meetings = useMeetings(project.id, filterOf(query));
  const members = useProjectMembers(project.id).data ?? [];
  return (
    <div data-testid={meetingsTestIds.slotMeetingsList}>
      <Body
        project={project}
        members={members}
        meetings={meetings}
        filtered={isFiltered(query)}
        unlinked={query.unlinked === true}
        words={query.words}
        onClear={clear}
      />
    </div>
  );
};

const HEADINGS = ['Date', 'Meeting', 'Attendees', 'Links', 'Files', 'Length'];

// The column headings above the rows (a desktop table; the phone shows cards, which need none). Visual only: each row is
// one link whose text already reads date, title, attendees and counts in order, so there is no ARIA table to head.
function Head() {
  return (
    <div
      data-testid={ids.head}
      aria-hidden="true"
      className={`hidden min-h-9 items-center gap-x-3 border-b border-edge bg-panel px-4 text-xs font-medium text-ink-muted ${MEETING_COLUMNS}`}
    >
      {HEADINGS.map((heading) => (
        <span key={heading}>{heading}</span>
      ))}
    </div>
  );
}

function Body({
  project,
  members,
  meetings,
  filtered,
  unlinked,
  words,
  onClear,
}: {
  project: ProjectDto;
  members: MemberDto[];
  meetings: ReturnType<typeof useMeetings>;
  filtered: boolean;
  unlinked: boolean;
  words: string | undefined;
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
  return (
    <>
      <Head />
      <ul className="bg-panel">
        {meetings.data.items.map((meeting: MeetingListItemDto, index) => (
          <MeetingGroupedRow
            key={meeting.key}
            heading={
              meeting.weekLabel !== meetings.data.items[index - 1]?.weekLabel
                ? meeting.weekLabel
                : null
            }
            projectKey={project.key}
            meeting={meeting}
            members={members}
            words={words}
          />
        ))}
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
  members,
  words,
}: {
  heading: string | null;
  projectKey: string;
  meeting: MeetingListItemDto;
  members: MemberDto[];
  words: string | undefined;
}) {
  return (
    <>
      {heading ? (
        <li
          data-testid={ids.week}
          className="border-b border-edge bg-canvas px-4 py-1.5 text-[11px] font-semibold tracking-wider text-ink-muted uppercase"
        >
          {heading}
        </li>
      ) : null}
      <MeetingRow projectKey={projectKey} meeting={meeting} members={members} words={words} />
    </>
  );
}
