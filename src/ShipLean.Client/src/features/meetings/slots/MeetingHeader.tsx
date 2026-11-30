import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';

export interface MeetingHeaderProps {
  project: ProjectDto;
  meetingKey: string;
}

// Title, the server's date label (the viewer's zone), duration and source.
export const MeetingHeader: FunctionComponent<MeetingHeaderProps> = ({ meetingKey }) => {
  const meeting = useMeeting(meetingKey).data;
  return (
    <header data-testid={meetingsTestIds.slotMeetingHeader} className="grid gap-1">
      {meeting ? (
        <>
          <h1
            data-testid={ids.headerTitle}
            className="m-0 text-[length:var(--text-lg)] font-semibold text-ink"
          >
            {meeting.title}
          </h1>
          <p className="m-0 flex flex-wrap gap-x-3 text-[length:var(--text-sm)] text-ink-muted">
            <span data-testid={ids.headerDate}>{meeting.startedAtLabel}</span>
            {meeting.durationMinutes === null ? null : (
              <span data-testid={ids.headerDuration}>{meeting.durationMinutes} min</span>
            )}
            {meeting.source === null ? null : (
              <span data-testid={ids.headerSource}>{meeting.source}</span>
            )}
          </p>
        </>
      ) : null}
    </header>
  );
};
