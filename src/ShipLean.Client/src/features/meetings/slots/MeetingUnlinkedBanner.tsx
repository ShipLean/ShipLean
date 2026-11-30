import type { FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useWorkItem } from '../../workItem/workItemApi';
import { meetingsLinksTestIds } from '../linksTestIds';
import { useMeeting } from '../hooks/useMeeting';

export interface MeetingUnlinkedBannerProps {
  project: ProjectDto;
  meetingKey: string;
}

// Opens the Links editor's picker: the editor owns its own state, so the banner presses its + Add link button.
function openLinkPicker() {
  document.querySelector<HTMLButtonElement>('section[aria-label="Links"] button')?.click();
}

// A meeting with no links says so until the first one, with four reminders for the post-processing. The reminders are
// only text: nothing about them is stored.
export const MeetingUnlinkedBanner: FunctionComponent<MeetingUnlinkedBannerProps> = ({
  project,
  meetingKey,
}) => {
  const item = useWorkItem(project.id, meetingKey).data;
  const meeting = useMeeting(meetingKey).data;
  if (!item || !meeting || item.links.length > 0) return null;
  const asText = meeting.attendees.filter((attendee) => attendee.memberId === null).length;
  const reminders = [
    'Links',
    asText > 0 ? `${asText} names kept as text` : 'Attendees',
    'Files shared in the call',
    'Anything to redact',
  ];
  return (
    <div
      role="note"
      data-testid={meetingsLinksTestIds.unlinkedBanner}
      className="mx-4 mt-3 flex flex-wrap items-center gap-2 rounded-card border border-warn bg-warn-soft px-3 py-2 text-[length:var(--text-sm)]"
    >
      <b className="font-semibold">Not linked to any work yet.</b>
      <span>
        Link it to the features, stories and bugs it touched, so they show this meeting and agents
        get its summary in their briefs.
      </span>
      <button
        type="button"
        data-testid={meetingsLinksTestIds.unlinkedAddLink}
        className="ml-auto h-7 rounded-control bg-signal px-3 text-[length:var(--text-xs)] text-white touch:h-[var(--touch-target)]"
        onClick={openLinkPicker}
      >
        + Add link
      </button>
      <ul className="m-0 flex basis-full list-none flex-wrap gap-x-3.5 p-0 text-[length:var(--text-xs)] text-ink-muted">
        {reminders.map((reminder) => (
          <li key={reminder}>○ {reminder}</li>
        ))}
      </ul>
    </div>
  );
};
