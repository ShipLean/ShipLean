import { useState, type FunctionComponent } from 'react';
import type { MeetingAttendeeDto, MeetingDto } from '@shiplean/core/api/meetings';
import type { MemberDto, ProjectDto } from '@shiplean/core/api/projects';
import { Avatar } from '../../../components/Avatar';
import { FieldMenu } from '../../workItem/form/FieldMenu';
import { useProjectMembers } from '../../workItem/workItemApi';
import { useMeeting } from '../hooks/useMeeting';
import { useUpdateMeeting } from '../hooks/useUpdateMeeting';
import { meetingsTestIds } from '../testIds';
import { suggestMember } from '../view/suggestMember';
import { meetingsViewTestIds as ids } from '../viewTestIds';

export interface MeetingAttendeesProps {
  project: ProjectDto;
  meetingKey: string;
}

const optionClass =
  'flex min-h-[30px] w-full items-center gap-2 rounded-control px-2 text-left text-[length:var(--text-sm)] text-ink hover:bg-signal-soft focus-visible:bg-signal-soft focus-visible:outline-none touch:min-h-[var(--touch-target)] touch:text-[length:var(--text-base)]';

const smallButton =
  'inline-flex h-7 items-center rounded-control border border-edge bg-panel px-2 text-[length:var(--text-xs)] text-ink hover:bg-signal-soft touch:h-9 touch:min-h-[var(--touch-target)] touch:text-[length:var(--text-sm)]';

// "Make text" is quiet: it shows on row hover and keyboard focus, and always on a touch screen, where there is no hover.
const quietButton =
  'inline-flex h-6 items-center rounded-control border border-edge bg-panel px-2 text-[length:var(--text-xs)] text-ink-muted opacity-0 hover:bg-signal-soft hover:text-ink focus-visible:opacity-100 group-focus-within:opacity-100 group-hover:opacity-100 touch:h-9 touch:min-h-[var(--touch-target)] touch:border-transparent touch:bg-transparent touch:text-[length:var(--text-sm)] touch:text-ink touch:opacity-100';

// A name kept as text: a dashed circle with its first letter.
function TextInitial({ name }: { name: string }) {
  const letter = name
    .replace(/[^\p{L}\p{N}]/gu, '')
    .slice(0, 1)
    .toUpperCase();
  return (
    <span
      aria-hidden="true"
      className="inline-grid h-5 w-5 flex-none place-items-center rounded-full border border-dashed border-ink-muted text-[9px] font-semibold text-ink-muted"
    >
      {letter}
    </span>
  );
}

// "Match…" on a text attendee: the member picker (FieldMenu: a popover, a bottom sheet on a phone) with a search field,
// the suggested member highlighted and never applied on its own, and "Keep as text" always last.
function MatchPicker({
  attendee,
  members,
  disabled,
  onPick,
}: {
  attendee: MeetingAttendeeDto;
  members: MemberDto[];
  disabled: boolean;
  onPick: (memberId: string) => void;
}) {
  const [search, setSearch] = useState('');
  const suggestion = suggestMember(attendee.name, members);
  const shown = members.filter((m) =>
    m.user.name.toLowerCase().includes(search.trim().toLowerCase()),
  );
  return (
    <FieldMenu
      buttonTestId={ids.attendeeMatch}
      buttonLabel={`Match “${attendee.name}” to a project member`}
      button={<span>Match…</span>}
    >
      {(close) => (
        <>
          <input
            type="search"
            data-testid={ids.attendeeSearch}
            className="field"
            placeholder="Search members"
            aria-label="Search members"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
          {shown.map((member) => {
            const suggested = suggestion?.memberId === member.user.id;
            return (
              <button
                key={member.user.id}
                type="button"
                role="menuitem"
                data-testid={ids.attendeeOption}
                data-suggested={suggested ? 'true' : undefined}
                disabled={disabled}
                className={`${optionClass} ${suggested ? 'bg-signal-soft' : ''}`}
                onClick={() => {
                  onPick(member.user.id);
                  close();
                }}
              >
                <Avatar {...member.user} />
                <span>{member.user.name}</span>
                {suggested ? (
                  <span data-testid={ids.attendeeSuggested} className="ml-auto text-ink-muted">
                    {suggestion?.why}
                  </span>
                ) : null}
              </button>
            );
          })}
          <div className="flex items-center gap-2 px-2 pt-1 text-[length:var(--text-xs)] text-ink-muted">
            <span>Guests and unknown speakers can stay as text.</span>
            <button
              type="button"
              role="menuitem"
              data-testid={ids.attendeeKeepText}
              className={`${smallButton} ml-auto`}
              onClick={close}
            >
              Keep as text
            </button>
          </div>
        </>
      )}
    </FieldMenu>
  );
}

// Every project member can edit work items (roles: member, admin), so every viewer who reaches this page gets the controls (D11).
export const MeetingAttendees: FunctionComponent<MeetingAttendeesProps> = ({
  project,
  meetingKey,
}) => {
  const meeting = useMeeting(meetingKey).data;
  const members = useProjectMembers(project.id).data ?? [];
  const update = useUpdateMeeting(project.id, meetingKey);
  const conflict = update.data?.kind === 'conflict' ? update.data.message : null;

  const change = (current: MeetingDto, position: number, memberId: string | null) => {
    update.mutate({
      revision: current.revision,
      title: null,
      startedAt: null,
      durationMinutes: null,
      source: null,
      summary: null,
      transcript: null,
      attendees: [{ position, memberId }],
    });
  };

  const face = (attendee: MeetingAttendeeDto) => {
    const member = members.find((m) => m.user.id === attendee.memberId)?.user;
    return attendee.memberId === null ? (
      <span className="inline-flex items-center gap-2">
        <TextInitial name={attendee.name} />
        <span data-testid={ids.attendeeText}>{attendee.name}</span>
      </span>
    ) : (
      <span data-testid={ids.attendeeMember} className="inline-flex items-center gap-2">
        <Avatar {...(member ?? { name: attendee.memberName ?? attendee.name, initials: null })} />
        {attendee.memberName}
      </span>
    );
  };

  const textCount = meeting?.attendees.filter((a) => a.memberId === null).length ?? 0;
  return (
    <section data-testid={meetingsTestIds.slotMeetingAttendees} className="grid gap-2">
      <h2 className="m-0 text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
        Attendees{' '}
        <span className="font-normal normal-case">{meeting ? meeting.attendees.length : ''}</span>
      </h2>
      {meeting && meeting.attendees.length > 0 ? (
        <>
          <ul className="m-0 grid list-none gap-px overflow-hidden rounded-panel border border-edge bg-edge p-0">
            {meeting.attendees.map((attendee) => (
              <li
                key={attendee.position}
                data-testid={ids.attendee}
                className="group flex min-h-8 flex-wrap items-center gap-2 bg-panel px-2 py-1 text-[length:var(--text-sm)] text-ink"
              >
                {face(attendee)}
                <span className="ml-auto inline-flex items-center gap-2">
                  {attendee.memberId === null ? (
                    <>
                      <span className="rounded-full bg-sunken px-2 text-[length:var(--text-xs)] text-ink-muted">
                        Text
                      </span>
                      <MatchPicker
                        attendee={attendee}
                        members={members}
                        disabled={update.isPending}
                        onPick={(memberId) => change(meeting, attendee.position, memberId)}
                      />
                    </>
                  ) : (
                    <button
                      type="button"
                      data-testid={ids.attendeeMakeText}
                      aria-label={`Make ${attendee.name} text`}
                      className={quietButton}
                      disabled={update.isPending}
                      onClick={() => change(meeting, attendee.position, null)}
                    >
                      Make text
                    </button>
                  )}
                </span>
              </li>
            ))}
          </ul>
          <p
            data-testid={ids.attendeesHint}
            className="m-0 text-[length:var(--text-sm)] text-ink-muted"
          >
            {textCount > 0
              ? `${textCount} name${textCount > 1 ? 's' : ''} kept as text: no single member matched. Match one, or leave guests as text.`
              : 'Every name matched a member.'}
          </p>
        </>
      ) : null}
      {conflict === null ? null : (
        <p
          data-testid={ids.attendeesConflict}
          role="alert"
          className="m-0 text-[length:var(--text-sm)] text-caution"
        >
          {conflict} The meeting was reloaded; try again.
        </p>
      )}
      {update.isError ? (
        <p
          data-testid={ids.attendeesError}
          role="alert"
          className="m-0 text-[length:var(--text-sm)] text-caution"
        >
          Could not save the attendee.
        </p>
      ) : null}
    </section>
  );
};
