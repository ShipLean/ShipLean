import { useState, type FunctionComponent } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { MeetingTextEditor } from '../edit/MeetingTextEditor';
import { meetingsEditTestIds as editIds } from '../editTestIds';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';

export interface MeetingTranscriptProps {
  project: ProjectDto;
  meetingKey: string;
}

// The transcript text with its Edit button. Mounted only once the section is expanded, so the transcript is fetched then.
function TranscriptBody({ project, meetingKey }: MeetingTranscriptProps) {
  const meeting = useMeeting(meetingKey, true);
  if (meeting.isPending) return <p className="m-0 text-ink-muted">Loading the transcript…</p>;
  if (meeting.isError)
    return (
      <p role="alert" className="m-0 text-caution">
        {meeting.error.message}
      </p>
    );
  const text = meeting.data.transcript ?? '';
  return (
    <div className="grid gap-2">
      <pre
        data-testid={editIds.transcriptText}
        className="m-0 max-w-full overflow-x-auto whitespace-pre-wrap break-words font-[family-name:var(--font-mono)] text-[length:var(--text-sm)]"
      >
        {text}
      </pre>
      <MeetingTextEditor
        projectId={project.id}
        meetingKey={meetingKey}
        field="transcript"
        text={text}
        revision={meeting.data.revision}
        monospace
      />
    </div>
  );
}

// The full transcript in a collapsible section, closed until asked for.
export const MeetingTranscript: FunctionComponent<MeetingTranscriptProps> = ({
  project,
  meetingKey,
}) => {
  const [open, setOpen] = useState(false);
  const meeting = useMeeting(meetingKey);
  return (
    <div data-testid={meetingsTestIds.slotMeetingTranscript}>
      {meeting.data?.hasTranscript ? (
        <section className="grid gap-2">
          <button
            type="button"
            data-testid={editIds.transcriptToggle}
            aria-expanded={open}
            className="cursor-pointer justify-self-start rounded-control border border-edge bg-panel px-3 py-1 text-[length:var(--text-sm)]"
            onClick={() => setOpen(!open)}
          >
            {open ? 'Hide transcript' : 'Show transcript'}
          </button>
          {meeting.data.transcriptEditedBy ? (
            // TODO: add the date label once the meeting DTO carries a server-made label for transcriptEditedAt.
            <p
              data-testid={editIds.transcriptEditedLine}
              className="m-0 text-[length:var(--text-sm)] text-ink-muted"
            >
              Transcript edited by {meeting.data.transcriptEditedBy}
            </p>
          ) : null}
          {open ? <TranscriptBody project={project} meetingKey={meetingKey} /> : null}
        </section>
      ) : null}
    </div>
  );
};
