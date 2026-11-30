import type { FunctionComponent } from 'react';
import type { MeetingAttendeeDto, MeetingDto } from '@shiplean/core/api/meetings';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { Avatar } from '../../../components/Avatar';
import { useProjectMembers } from '../../workItem/workItemApi';
import { useMeeting } from '../hooks/useMeeting';
import { useUpdateMeeting } from '../hooks/useUpdateMeeting';
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';

export interface MeetingAttendeesProps {
  project: ProjectDto;
  meetingKey: string;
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
      <span data-testid={ids.attendeeText}>{attendee.name}</span>
    ) : (
      <span data-testid={ids.attendeeMember} className="inline-flex items-center gap-1">
        <Avatar {...(member ?? { name: attendee.memberName ?? attendee.name, initials: null })} />
        {attendee.memberName}
      </span>
    );
  };

  return (
    <section data-testid={meetingsTestIds.slotMeetingAttendees} className="grid gap-2">
      {meeting && meeting.attendees.length > 0 ? (
        <ul className="m-0 grid list-none gap-1 p-0">
          {meeting.attendees.map((attendee) => (
            <li
              key={attendee.position}
              data-testid={ids.attendee}
              className="flex flex-wrap items-center gap-2 text-[length:var(--text-sm)] text-ink"
            >
              {face(attendee)}
              {attendee.memberId === null ? (
                <select
                  data-testid={ids.attendeeMatch}
                  className="field"
                  aria-label={`Match ${attendee.name} to member`}
                  value=""
                  disabled={update.isPending}
                  onChange={(event) => {
                    if (event.target.value !== '')
                      change(meeting, attendee.position, event.target.value);
                  }}
                >
                  <option value="">Match to member</option>
                  {members.map((m) => (
                    <option key={m.user.id} value={m.user.id}>
                      {m.user.name}
                    </option>
                  ))}
                </select>
              ) : (
                <button
                  type="button"
                  data-testid={ids.attendeeMakeText}
                  className="btn-ghost"
                  disabled={update.isPending}
                  onClick={() => change(meeting, attendee.position, null)}
                >
                  Make text
                </button>
              )}
            </li>
          ))}
        </ul>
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
