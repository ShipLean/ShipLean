import type { WorkItemLinkRowDto } from '@shiplean/core/api/linkCards';
import { Link } from 'react-router-dom';
import { TypeIcon } from '../../../../components/TypeIcon';
import { routePath } from '../../../../routes';
import { MEETING_TYPE } from '../../../workItem/links/linkTypes';
import { featureTestIds as ids } from '../../testIds';

// One linked meeting (D24), styled like the work item editor's meeting row: its date, from the server, where other rows show a state,
// and its summary on hover over the title. It opens the meeting page.
export function MeetingLinkRow({
  row,
  projectKey,
}: {
  row: WorkItemLinkRowDto;
  projectKey: string;
}) {
  if (!row.meeting) return null;
  return (
    <li
      data-testid={ids.linkMeetingRow}
      data-key={row.key}
      className="flex items-center gap-2 border-t border-edge px-2 py-1.5 text-[length:var(--text-sm)] first:border-t-0 touch:min-h-[var(--touch-target)]"
    >
      <TypeIcon type={MEETING_TYPE} />
      <span className="w-20 shrink-0 text-ink-muted touch:w-auto touch:whitespace-nowrap">
        {row.key}
      </span>
      <Link
        data-testid={ids.linkMeeting}
        to={routePath('meeting', { key: projectKey, meetingKey: row.key })}
        title={row.meeting.summary ?? undefined}
        className="min-w-0 flex-1 truncate text-signal hover:underline touch:flex touch:min-h-[var(--touch-target)] touch:items-center touch:overflow-visible touch:whitespace-normal"
      >
        {row.title}
      </Link>
      <span
        data-testid={ids.linkMeetingAt}
        className="shrink-0 text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted tabular-nums"
      >
        {row.meeting.startedAtLabel}
      </span>
    </li>
  );
}
