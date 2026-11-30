import { useState, type FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useProjectMembers } from '../../workItem/workItemApi';
import { useMeetings } from '../hooks/useMeetings';
import { filterOf } from '../list/meetingsQuery';
import { MeetingsSearchBox } from '../list/MeetingsSearchBox';
import { useMeetingsQuery } from '../list/useMeetingsQuery';
import { meetingsListTestIds as ids } from '../listTestIds';
import { meetingsTestIds } from '../testIds';

export interface MeetingsFiltersProps {
  project: ProjectDto;
}

const seg =
  'cursor-pointer px-3 py-1 aria-pressed:bg-canvas aria-pressed:font-semibold touch:min-h-[var(--touch-target)]';

const MEMBER_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

// The search box over titles and summaries, a date range, an attendee (a project member, sent as the member id, or a name kept as text,
// sent as that name; the names come with the unfiltered list), and All / No links (the post-processing queue:
// meetings nobody has tied to work yet, with its size). Each writes its query parameter. On a phone the date and attendee
// filters sit behind a Filters button.
export const MeetingsFilters: FunctionComponent<MeetingsFiltersProps> = ({ project }) => {
  const { query, change } = useMeetingsQuery();
  const [open, setOpen] = useState(false);
  const everything = useMeetings(project.id);
  const queue = useMeetings(project.id, { unlinked: true });
  const shown = useMeetings(project.id, filterOf(query));
  const memberRead = useProjectMembers(project.id);
  const members = memberRead.data ?? [];
  const kept = everything.data?.textAttendees ?? [];
  const chosen = query.attendee;
  const isMember = !!chosen && members.some((m) => m.user.id === chosen);
  // A value in the address that the options do not carry stays selected, so the select never shows "Anyone" while the
  // list is filtered by it: a name (still loading, or past the cap) joins the names kept as text; an id that is no member
  // once the members have loaded (someone who left the project, or a name that happens to look like an id) gets its own row.
  const strayName =
    chosen && !isMember && !kept.includes(chosen) && !MEMBER_ID.test(chosen) ? [chosen] : [];
  const strayId =
    chosen && !isMember && !kept.includes(chosen) && MEMBER_ID.test(chosen) && memberRead.data
      ? chosen
      : null;
  const textNames = [...kept, ...strayName];
  return (
    <div
      data-testid={meetingsTestIds.slotMeetingsFilters}
      className="flex flex-wrap items-center gap-2 border-b border-edge bg-panel px-4 py-2"
    >
      <MeetingsSearchBox value={query.words ?? ''} onWrite={(words) => change({ words })} />
      <span
        data-testid={ids.dateFilters}
        className={`items-center gap-2 text-xs text-ink-muted ${open ? 'flex touch:w-full touch:flex-wrap' : 'flex touch:hidden'}`}
      >
        From
        <input
          data-testid={ids.from}
          type="date"
          aria-label="From date"
          className="field w-[132px] touch:h-[var(--touch-target)]"
          value={query.from ?? ''}
          max={query.to}
          onChange={(event) => change({ from: event.target.value || undefined })}
        />
        to
        <input
          data-testid={ids.to}
          type="date"
          aria-label="To date"
          className="field w-[132px] touch:h-[var(--touch-target)]"
          value={query.to ?? ''}
          min={query.from}
          onChange={(event) => change({ to: event.target.value || undefined })}
        />
        <select
          data-testid={ids.attendee}
          className="field w-[140px] touch:h-[var(--touch-target)] touch:w-full"
          aria-label="Attendee"
          value={
            chosen && (isMember || textNames.includes(chosen) || chosen === strayId) ? chosen : ''
          }
          onChange={(event) => change({ attendee: event.target.value || undefined })}
        >
          <option value="">Anyone</option>
          {members.map((member) => (
            <option key={member.user.id} value={member.user.id}>
              {member.user.name}
            </option>
          ))}
          {strayId ? (
            <option data-testid={ids.attendeeStray} value={strayId}>
              Not in this project
            </option>
          ) : null}
          {textNames.length > 0 ? (
            <optgroup data-testid={ids.attendeeText} label="Kept as text">
              {textNames.map((name) => (
                <option key={name} value={name}>
                  {name}
                </option>
              ))}
            </optgroup>
          ) : null}
        </select>
      </span>
      <div
        role="group"
        aria-label="Links"
        className="flex overflow-hidden rounded-control border border-edge bg-panel"
      >
        <button
          type="button"
          data-testid={ids.all}
          className={seg}
          aria-pressed={query.unlinked !== true}
          onClick={() => change({ unlinked: undefined })}
        >
          All
        </button>
        <button
          type="button"
          data-testid={ids.unlinked}
          className={`${seg} border-l border-edge`}
          aria-pressed={query.unlinked === true}
          title="Meetings not linked to any work item yet"
          onClick={() => change({ unlinked: true })}
        >
          No links
          {queue.data && queue.data.total > 0 ? (
            <span
              data-testid={ids.queueCount}
              className="ml-1.5 inline-grid h-4 min-w-[18px] place-items-center rounded-full bg-[color-mix(in_srgb,var(--color-warn)_26%,transparent)] px-1.5 text-[10px] font-semibold"
            >
              {queue.data.total}
            </span>
          ) : null}
        </button>
      </div>
      <button
        type="button"
        data-testid={ids.filtersButton}
        className="btn hidden touch:inline-flex"
        aria-expanded={open}
        onClick={() => setOpen(!open)}
      >
        Filters
      </button>
      <span className="flex-1" />
      {everything.data && shown.data ? (
        <span data-testid={ids.count} className="text-xs text-ink-muted touch:hidden">
          {shown.data.total} of {everything.data.total} meetings
        </span>
      ) : null}
    </div>
  );
};
