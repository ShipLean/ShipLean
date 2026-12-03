import { useState, type FunctionComponent } from 'react';
import { Link } from 'react-router-dom';
import { meetingSourceLabels } from '@shiplean/core/api/meetings';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { TypeIcon } from '../../../components/TypeIcon';
import { showToast } from '../../../components/toastStore';
import { routePath } from '../../../routes';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';
import { meetingsViewTestIds as ids } from '../viewTestIds';
import { MeetingDetailsDialog } from './MeetingDetailsDialog';

export interface MeetingHeaderProps {
  project: ProjectDto;
  meetingKey: string;
}

const dot = (
  <span aria-hidden="true" className="h-[3px] w-[3px] rounded-full bg-current opacity-60" />
);

// "← Meetings" (desktop only; the phone's top bar goes back), the type badge, key and title with Edit details and Copy link on the
// right, then "<day> 2026, <start>–<end> · <n> min · <source> · <external ID> and "Open in <source> ↗" when the source has a deep link · Added by <name> through add_meeting, <when>", as in the mock-up
// (design/screens/meeting.html). Every label is made by the server in the viewer's zone.
export const MeetingHeader: FunctionComponent<MeetingHeaderProps> = ({ project, meetingKey }) => {
  const meeting = useMeeting(meetingKey).data;
  const [editing, setEditing] = useState(false);
  const copyLink = async () => {
    if (!meeting) return;
    try {
      await navigator.clipboard.writeText(new URL(meeting.openUrl, document.baseURI).href);
      showToast(`Copied a link to ${meeting.key}`);
    } catch {
      showToast('Could not copy the link', { tone: 'danger' });
    }
  };
  return (
    <header
      data-testid={meetingsTestIds.slotMeetingHeader}
      className="grid gap-1 border-b border-edge pb-3"
    >
      <Link
        data-testid={ids.headerBack}
        to={routePath('meetings', { key: project.key })}
        className="justify-self-start text-[length:var(--text-sm)] text-ink-muted no-underline hover:text-signal hover:underline touch:hidden"
      >
        ← Meetings
      </Link>
      {meeting ? (
        <>
          <div className="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
            <TypeIcon type="meeting" />
            <span
              data-testid={ids.headerKey}
              className="font-[family-name:var(--font-mono)] text-[length:var(--text-xs)] text-ink-muted"
            >
              {meeting.key}
            </span>
            <h1
              data-testid={ids.headerTitle}
              className="m-0 min-w-0 text-[length:var(--text-lg)] leading-[1.3] font-semibold text-ink touch:order-3 touch:basis-full"
            >
              {meeting.title}
            </h1>
            <span className="flex-1" />
            <button
              type="button"
              data-testid={ids.headerEdit}
              className="btn"
              onClick={() => setEditing(true)}
            >
              Edit details
            </button>
            <button
              type="button"
              data-testid={ids.headerCopy}
              className="btn-plain"
              title="Copy link"
              onClick={() => void copyLink()}
            >
              Copy link
            </button>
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
                <span data-testid={ids.headerSource}>{meetingSourceLabels[meeting.source]}</span>
              </>
            )}
            {meeting.externalId === null ? null : (
              <>
                {dot}
                <code
                  data-testid={ids.headerExternalId}
                  title={`External ID: ${meeting.externalId}`}
                  className="max-w-[16rem] truncate font-[family-name:var(--font-mono)] text-[length:var(--text-sm)]"
                >
                  {meeting.externalId}
                </code>
                {meeting.externalUrl === null || meeting.source === null ? null : (
                  <a
                    data-testid={ids.headerExternalLink}
                    href={meeting.externalUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="text-signal no-underline hover:underline"
                  >
                    Open in {meetingSourceLabels[meeting.source]} ↗
                  </a>
                )}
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
          {editing ? (
            <MeetingDetailsDialog
              projectId={project.id}
              meeting={meeting}
              onClose={() => setEditing(false)}
            />
          ) : null}
        </>
      ) : null}
    </header>
  );
};
