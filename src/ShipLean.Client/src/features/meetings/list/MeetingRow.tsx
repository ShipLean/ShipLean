import { Link } from 'react-router-dom';
import type { MeetingAttendeeDto, MeetingListItemDto } from '@shiplean/core/api/meetings';
import { Avatar } from '../../../components/Avatar';
import { routePath } from '../../../routes';
import { meetingsListTestIds as ids } from '../listTestIds';

const initialsOf = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0].toUpperCase())
    .join('');

// A member shows as an avatar, an attendee kept as text (the speaker as transcribed) by its name.
function Attendee({ attendee }: { attendee: MeetingAttendeeDto }) {
  return attendee.memberName === null ? (
    <span data-testid={ids.rowAttendee} data-member="false" className="text-ink-muted">
      {attendee.name}
    </span>
  ) : (
    <span data-testid={ids.rowAttendee} data-member="true">
      <Avatar name={attendee.memberName} initials={initialsOf(attendee.memberName)} />
    </span>
  );
}

const plural = (count: number, one: string) => `${count} ${one}${count === 1 ? '' : 's'}`;

export function MeetingRow({
  projectKey,
  meeting,
}: {
  projectKey: string;
  meeting: MeetingListItemDto;
}) {
  return (
    <li>
      <Link
        data-testid={ids.row}
        data-key={meeting.key}
        to={routePath('meeting', { key: projectKey, meetingKey: meeting.key })}
        className="flex flex-col gap-1 border-b border-edge px-4 py-2.5 text-ink hover:bg-panel touch:min-h-[var(--touch-target)]"
      >
        <span className="flex flex-wrap items-baseline gap-x-3">
          <span data-testid={ids.rowTitle} className="font-semibold">
            {meeting.title}
          </span>
          <span data-testid={ids.rowDate} className="text-ink-muted">
            {meeting.startedAtLabel}
          </span>
        </span>
        <span className="flex flex-wrap items-center gap-x-3 gap-y-1">
          {meeting.attendees.map((attendee) => (
            <Attendee key={attendee.position} attendee={attendee} />
          ))}
          <span data-testid={ids.rowLinks} className="text-ink-muted">
            {plural(meeting.linkCount, 'link')}
          </span>
          <span data-testid={ids.rowAttachments} className="text-ink-muted">
            {plural(meeting.attachmentCount, 'attachment')}
          </span>
        </span>
      </Link>
    </li>
  );
}
