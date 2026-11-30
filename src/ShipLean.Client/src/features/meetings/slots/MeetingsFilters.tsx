import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { isFiltered } from '../list/meetingsQuery';
import { MeetingsSearchBox } from '../list/MeetingsSearchBox';
import { useMeetingsQuery } from '../list/useMeetingsQuery';
import { meetingsListTestIds as ids } from '../listTestIds';
import { meetingsTestIds } from '../testIds';

export interface MeetingsFiltersProps {
  project: ProjectDto;
}

// The search box over title and summary, a date range, an attendee, and "Has no links" (the post-processing queue: meetings
// nobody has tied to work yet). Each writes its query parameter.
export const MeetingsFilters: FunctionComponent<MeetingsFiltersProps> = () => {
  const { query, change, clear } = useMeetingsQuery();
  return (
    <div
      data-testid={meetingsTestIds.slotMeetingsFilters}
      className="flex flex-wrap items-center gap-2 px-4 pt-3"
    >
      <MeetingsSearchBox value={query.q ?? ''} onWrite={(q) => change({ q })} />
      <label className="flex items-center gap-1.5 text-ink-muted">
        From
        <input
          data-testid={ids.from}
          type="date"
          className="field touch:h-[var(--touch-target)]"
          value={query.from ?? ''}
          max={query.to}
          onChange={(event) => change({ from: event.target.value || undefined })}
        />
      </label>
      <label className="flex items-center gap-1.5 text-ink-muted">
        To
        <input
          data-testid={ids.to}
          type="date"
          className="field touch:h-[var(--touch-target)]"
          value={query.to ?? ''}
          min={query.from}
          onChange={(event) => change({ to: event.target.value || undefined })}
        />
      </label>
      <input
        data-testid={ids.attendee}
        type="text"
        className="field w-[160px] touch:h-[var(--touch-target)] touch:w-full"
        placeholder="Attendee"
        aria-label="Attendee"
        value={query.attendee ?? ''}
        onChange={(event) => change({ attendee: event.target.value || undefined })}
      />
      <label className="flex items-center gap-1.5 touch:min-h-[var(--touch-target)]">
        <input
          data-testid={ids.unlinked}
          type="checkbox"
          checked={query.unlinked === true}
          onChange={() => change({ unlinked: query.unlinked ? undefined : true })}
        />
        Has no links (to process)
      </label>
      {isFiltered(query) ? (
        <button
          type="button"
          data-testid={ids.clear}
          className="btn-ghost touch:min-h-[var(--touch-target)]"
          onClick={clear}
        >
          Clear
        </button>
      ) : null}
    </div>
  );
};
