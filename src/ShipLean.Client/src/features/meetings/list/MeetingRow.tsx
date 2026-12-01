import { Link } from 'react-router-dom';
import {
  meetingSourceLabels,
  type MeetingAttendeeDto,
  type MeetingListItemDto,
} from '@shiplean/core/api/meetings';
import type { MemberDto } from '@shiplean/core/api/projects';
import { Avatar } from '../../../components/Avatar';
import { routePath } from '../../../routes';
import { meetingsListTestIds as ids } from '../listTestIds';
import { Highlight } from './Highlight';
import { MEETING_COLUMNS } from './meetingColumns';

const MAX_MEMBERS = 4;
// Two-line cards have less room: three avatars, then +n.
const MAX_MEMBERS_PHONE = 3;

const initialsOf = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0].toUpperCase())
    .join('');

const textInitial = (name: string) =>
  name
    .replace(/[^A-Za-z0-9]/g, '')
    .slice(0, 1)
    .toUpperCase() || '?';

// Members as an overlapping avatar run, then the first name kept as text with a dashed initial (so it never reads as a
// member) and +n for the rest.
function Attendees({
  attendees,
  members: projectMembers,
}: {
  attendees: MeetingAttendeeDto[];
  members: MemberDto[];
}) {
  const members = attendees.filter((attendee) => attendee.memberName !== null);
  const texts = attendees.filter((attendee) => attendee.memberName === null);
  const names = attendees.map((a) => a.memberName ?? `${a.name} (text)`).join(', ');
  return (
    <span className="flex min-w-0 items-center gap-0.5" title={names}>
      {members.slice(0, MAX_MEMBERS).map((attendee, index) => (
        <span
          key={attendee.position}
          data-testid={ids.rowAttendee}
          data-member="true"
          className={index >= MAX_MEMBERS_PHONE ? 'touch:hidden' : undefined}
        >
          <Avatar
            name={attendee.memberName ?? undefined}
            initials={initialsOf(attendee.memberName ?? '')}
            {...projectMembers.find((m) => m.user.id === attendee.memberId)?.user}
          />
        </span>
      ))}
      {texts.slice(0, 1).map((attendee) => (
        <span
          key={attendee.position}
          data-testid={ids.rowAttendee}
          data-member="false"
          className="flex min-w-0 items-center gap-1"
        >
          <span
            aria-hidden
            className="inline-grid size-5 flex-none place-items-center rounded-full border border-dashed border-ink-muted text-[9px] font-semibold text-ink-muted"
          >
            {textInitial(attendee.name)}
          </span>
          <span className="max-w-[150px] truncate text-xs text-ink-muted">{attendee.name}</span>
        </span>
      ))}
      {texts.length > 1 ? (
        <span className="text-xs text-ink-muted">+{texts.length - 1}</span>
      ) : null}
      {members.length > MAX_MEMBERS ? (
        <span className="text-xs text-ink-muted touch:hidden">+{members.length - MAX_MEMBERS}</span>
      ) : null}
      {members.length > MAX_MEMBERS_PHONE ? (
        <span className="hidden text-xs text-ink-muted touch:inline">
          +{members.length - MAX_MEMBERS_PHONE}
        </span>
      ) : null}
    </span>
  );
}

function Count({
  testId,
  count,
  noun,
  children,
}: {
  testId: string;
  count: number;
  noun: string;
  children: string;
}) {
  return (
    <span
      data-testid={testId}
      aria-label={`${count} ${noun}${count === 1 ? '' : 's'}`}
      className={`inline-flex items-center gap-1 text-sm tabular-nums ${count === 0 ? 'text-ink-muted opacity-55' : ''}`}
    >
      <svg
        viewBox="0 0 16 16"
        width="13"
        height="13"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.5"
        strokeLinecap="round"
        aria-hidden
      >
        <path d={children} />
      </svg>
      {count}
    </span>
  );
}

const LINK_PATH = 'M6.5 9.5l3-3M7 4.5l1-1a2.8 2.8 0 0 1 4 4l-1 1M9 11.5l-1 1a2.8 2.8 0 0 1-4-4l1-1';
const CLIP_PATH =
  'M10.5 5l-4.6 4.6a1.3 1.3 0 0 0 1.8 1.8l5-5a2.6 2.6 0 0 0-3.7-3.7l-5 5a3.9 3.9 0 0 0 5.5 5.5l4-4';

// One meeting: date and time, the type tile with the title, key and the No links chip, attendees, and the counts. At touch
// widths the same row wraps to two lines.
export function MeetingRow({
  projectKey,
  meeting,
  members,
  words,
}: {
  projectKey: string;
  meeting: MeetingListItemDto;
  // The project's members: a matched attendee's avatar takes their colour and photo.
  members: MemberDto[];
  // The search words to mark in the title and the summary line.
  words?: string;
}) {
  // The server's label is "Mon 19 Oct, 09:10": the day, then the time.
  const [day, time] = meeting.startedAtLabel.split(', ');
  return (
    <li>
      <Link
        data-testid={ids.row}
        data-key={meeting.key}
        to={routePath('meeting', { key: projectKey, meetingKey: meeting.key })}
        className={`flex flex-wrap items-center gap-x-3 gap-y-1 border-b border-edge px-4 py-2 text-ink hover:bg-canvas min-[901px]:min-h-[46px] touch:min-h-[var(--touch-target)] touch:py-2.5 ${MEETING_COLUMNS}`}
      >
        <span
          data-testid={ids.rowDate}
          className="whitespace-nowrap tabular-nums touch:order-2 touch:text-xs touch:text-ink-muted"
        >
          <span className="font-medium touch:font-normal">{day}</span>
          {time ? (
            <span className="ml-1.5 text-xs text-ink-muted touch:ml-0">
              <span aria-hidden className="hidden touch:inline">
                {' · '}
              </span>
              {time}
            </span>
          ) : null}
        </span>
        <span className="flex min-w-0 flex-col touch:order-1 touch:w-full">
          <span className="flex min-w-0 items-center gap-1.5">
            <span
              aria-hidden
              className="inline-grid size-4 flex-none place-items-center rounded-sm bg-[var(--type-meeting)] text-[9px] font-bold text-signal-ink"
            >
              M
            </span>
            <span data-testid={ids.rowTitle} className="truncate font-medium touch:flex-1">
              <Highlight text={meeting.title} words={words} />
            </span>
            <span
              data-testid={ids.rowKey}
              className="font-mono text-xs text-ink-muted touch:hidden"
            >
              {meeting.key}
            </span>
            {meeting.linkCount === 0 ? (
              <span
                data-testid={ids.rowNoLinks}
                title="Not linked to any work item yet"
                className="rounded-full bg-[color-mix(in_srgb,var(--color-warn)_20%,transparent)] px-2 text-[11px] leading-[18px] whitespace-nowrap"
              >
                No links
              </span>
            ) : null}
          </span>
          {meeting.summaryLine ? (
            <span
              data-testid={ids.rowSummary}
              className="truncate text-xs text-ink-muted touch:line-clamp-2 touch:text-sm touch:whitespace-normal"
            >
              <Highlight text={meeting.summaryLine} words={words} />
            </span>
          ) : null}
        </span>
        <span className="min-w-0 touch:order-3 touch:flex-1 touch:basis-0">
          <Attendees attendees={meeting.attendees} members={members} />
        </span>
        <span className="flex items-center gap-3 min-[901px]:contents touch:order-4 touch:ml-auto">
          <Count testId={ids.rowLinks} count={meeting.linkCount} noun="link">
            {LINK_PATH}
          </Count>
          <Count testId={ids.rowAttachments} count={meeting.attachmentCount} noun="attachment">
            {CLIP_PATH}
          </Count>
        </span>
        {meeting.durationMinutes !== null || meeting.source !== null ? (
          <span
            data-testid={ids.rowLength}
            className="truncate text-xs whitespace-nowrap text-ink-muted touch:hidden"
          >
            {[
              meeting.durationMinutes === null ? null : `${meeting.durationMinutes} min`,
              meeting.source === null ? null : meetingSourceLabels[meeting.source],
            ]
              .filter(Boolean)
              .join(' · ')}
          </span>
        ) : (
          <span className="touch:hidden" />
        )}
      </Link>
    </li>
  );
}
