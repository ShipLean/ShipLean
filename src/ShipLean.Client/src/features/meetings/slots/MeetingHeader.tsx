import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';

export interface MeetingHeaderProps {
  project: ProjectDto;
  meetingKey: string;
}

const dot = (
  <span aria-hidden="true" className="h-[3px] w-[3px] rounded-full bg-current opacity-60" />
);

// Key and title, then "<day> 2026, <start>–<end> · <n> min · <source> · Added by <name> through add_meeting, <when>", as in the mock-up
// (design/screens/meeting.html). Every label is made by the server in the viewer's zone.
export const MeetingHeader: FunctionComponent<MeetingHeaderProps> = ({ meetingKey }) => {
  const meeting = useMeeting(meetingKey).data;
  return (
    <header data-testid={meetingsTestIds.slotMeetingHeader} className="grid gap-1">
      {meeting ? (
        <>
          <div className="flex flex-wrap items-baseline gap-x-2">
            <span
              data-testid={ids.headerKey}
              className="font-[family-name:var(--font-mono)] text-[length:var(--text-xs)] text-ink-muted"
            >
              {meeting.key}
            </span>
            <h1
              data-testid={ids.headerTitle}
              className="m-0 text-[length:var(--text-xl)] font-semibold text-ink"
            >
              {meeting.title}
            </h1>
          </div>
          <p className="m-0 flex flex-wrap items-center gap-x-3 gap-y-1 text-[length:var(--text-sm)] text-ink-muted">
            <span>
              <b data-testid={ids.headerDate} className="font-medium text-ink">
                {meeting.startedDayLabel}
              </b>
              <span data-testid={ids.headerTime}>, {meeting.timeRangeLabel}</span>
            </span>
            {meeting.durationMinutes === null ? null : (
              <>
                {dot}
                <span data-testid={ids.headerDuration}>{meeting.durationMinutes} min</span>
              </>
            )}
            {meeting.source === null ? null : (
              <>
                {dot}
                <span data-testid={ids.headerSource}>{meeting.source}</span>
              </>
            )}
            {dot}
            <span data-testid={ids.headerAdded}>
              Added
              {meeting.addedByName === null ? null : (
                <>
                  {' by '}
                  <span data-testid={ids.headerAddedBy}>{meeting.addedByName}</span>
                </>
              )}
              {meeting.addedVia === null ? null : (
                <>
                  {' through '}
                  <code
                    data-testid={ids.headerAddedVia}
                    className="font-[family-name:var(--font-mono)] text-[length:var(--text-sm)]"
                  >
                    {meeting.addedVia}
                  </code>
                </>
              )}
              , <span data-testid={ids.headerAddedAt}>{meeting.addedAtLabel}</span>
            </span>
          </p>
        </>
      ) : null}
    </header>
  );
};
