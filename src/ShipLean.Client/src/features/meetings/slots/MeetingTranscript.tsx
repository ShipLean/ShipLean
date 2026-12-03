import { Fragment, useState, type FunctionComponent } from 'react';
import { meetingSourceLabels, type MeetingDto } from '@shiplean/core/api/meetings';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { MeetingTextEditor } from '../edit/MeetingTextEditor';
import { parseTranscript, REDACTED, transcriptOpening } from '../edit/transcriptText';
import { meetingsEditTestIds as editIds } from '../editTestIds';
import { useMeeting } from '../hooks/useMeeting';
import { meetingsTestIds } from '../testIds';

export interface MeetingTranscriptProps {
  project: ProjectDto;
  meetingKey: string;
}

const smallButton =
  'cursor-pointer rounded-control border border-edge bg-panel px-2 text-[length:var(--text-xs)] leading-[20px] touch:min-h-(--touch-target)';

const plural = (count: number, noun: string) => `${count} ${noun}${count === 1 ? '' : 's'}`;

// A redaction shows as a chip, so it reads as taken out and not as something somebody typed.
function WithRedactions({ text }: { text: string }) {
  const parts = text.split(REDACTED);
  return (
    <>
      {parts.map((part, index) => (
        <Fragment key={index}>
          {index > 0 ? (
            <span
              data-testid={editIds.redactedMark}
              className="rounded-sm bg-sunken px-1 font-[family-name:var(--font-mono)] text-[length:var(--text-xs)] text-ink-muted"
            >
              {REDACTED}
            </span>
          ) : null}
          {part}
        </Fragment>
      ))}
    </>
  );
}

// A speaker counts as a member when an attendee with that name is matched to one; the rest show muted.
function isMember(meeting: MeetingDto, speaker: string) {
  return meeting.attendees.some(
    (a) => a.memberId !== null && (a.name === speaker || a.memberName === speaker),
  );
}

// The transcript text: three columns (time, speaker, text) when its lines start "[hh:mm:ss] Name:", otherwise as given.
// Display only: the stored text is untouched (D9, D27).
function TranscriptText({ meeting, text }: { meeting: MeetingDto; text: string }) {
  const rows = parseTranscript(text);
  if (!rows) {
    return (
      <pre
        data-testid={editIds.transcriptText}
        className="m-0 max-h-[460px] max-w-[860px] overflow-auto whitespace-pre-wrap break-words rounded-control border border-edge bg-canvas p-3 font-[family-name:var(--font-mono)] text-[length:var(--text-sm)]"
      >
        <WithRedactions text={text} />
      </pre>
    );
  }
  return (
    <div
      role="log"
      aria-label="Transcript"
      data-testid={editIds.transcriptText}
      className="max-h-[460px] max-w-[860px] overflow-auto rounded-control border border-edge bg-canvas"
    >
      {rows.map((row, index) => (
        <p
          key={index}
          data-testid={editIds.transcriptRow}
          className="m-0 grid grid-cols-[3.6rem_9.5rem_minmax(0,1fr)] gap-x-2 border-t border-edge px-3 py-1.5 text-[length:var(--text-sm)] first:border-t-0 phone:grid-cols-[3.6rem_minmax(0,1fr)]"
        >
          <span className="font-[family-name:var(--font-mono)] text-[length:var(--text-xs)] text-ink-muted">
            {row.time}
          </span>
          <span
            data-testid={editIds.transcriptSpeaker}
            title={row.speaker}
            className={`truncate ${isMember(meeting, row.speaker) ? 'font-semibold' : 'font-medium text-ink-muted'}`}
          >
            {row.speaker}
          </span>
          <span className="phone:col-span-2">
            <WithRedactions text={row.text} />
          </span>
        </p>
      ))}
    </div>
  );
}

// Mounted only once the section is open, so the transcript is fetched then.
function TranscriptBody({
  project,
  meetingKey,
  editing,
  onClose,
}: MeetingTranscriptProps & { editing: boolean; onClose: () => void }) {
  const meeting = useMeeting(meetingKey, true);
  if (meeting.isPending) return <p className="m-0 text-ink-muted">Loading the transcript…</p>;
  if (meeting.isError) {
    return (
      <p role="alert" className="m-0 text-caution">
        {meeting.error.message}
      </p>
    );
  }
  const text = meeting.data.transcript ?? '';
  return editing ? (
    <MeetingTextEditor
      projectId={project.id}
      meetingKey={meetingKey}
      field="transcript"
      text={text}
      revision={meeting.data.revision}
      onClose={onClose}
    />
  ) : (
    <TranscriptText meeting={meeting.data} text={text} />
  );
}

// The full transcript in a collapsible section, closed until asked for. Edit opens the editor (and the section).
export const MeetingTranscript: FunctionComponent<MeetingTranscriptProps> = ({
  project,
  meetingKey,
}) => {
  const [open, setOpen] = useState(false);
  const [editing, setEditing] = useState(false);
  const meeting = useMeeting(meetingKey);
  const data = meeting.data;
  return (
    <div data-testid={meetingsTestIds.slotMeetingTranscript}>
      {data?.hasTranscript ? (
        <section className="grid gap-2">
          <header className="flex min-h-6 flex-wrap items-center gap-x-2 gap-y-1">
            <h2 className="m-0 text-[length:var(--text-md)] font-semibold">Transcript</h2>
            {data.transcriptLineCount !== null && data.transcriptWordCount !== null ? (
              <span
                data-testid={editIds.transcriptCounts}
                className="text-[length:var(--text-xs)] text-ink-muted tabular-nums"
              >
                {`${plural(data.transcriptLineCount, 'line')} · ${plural(data.transcriptWordCount, 'word')}`}
              </span>
            ) : null}
            {data.source !== null && data.source !== 'other' ? (
              <span className="text-[length:var(--text-xs)] text-ink-muted">
                {`As ${meetingSourceLabels[data.source]} gave it`}
              </span>
            ) : null}
            <span className="flex-1" />
            {editing ? null : (
              <>
                <button
                  type="button"
                  data-testid={editIds.transcriptToggle}
                  aria-expanded={open}
                  aria-label={open ? 'Hide transcript' : 'Show transcript'}
                  className={smallButton}
                  onClick={() => setOpen(!open)}
                >
                  {open ? 'Hide' : 'Show'}
                </button>
                <button
                  type="button"
                  data-testid={editIds.transcriptEdit}
                  className={smallButton}
                  onClick={() => setEditing(true)}
                >
                  Edit
                </button>
              </>
            )}
          </header>
          {data.transcriptEditedBy ? (
            <p
              data-testid={editIds.transcriptEditedLine}
              className="m-0 text-[length:var(--text-xs)] text-ink-muted"
            >
              {`Transcript edited by ${data.transcriptEditedBy}${data.transcriptEditedAtLabel === null ? '' : `, ${data.transcriptEditedAtLabel}`}. The text before the edit can't be shown: it no longer exists.`}
            </p>
          ) : null}
          {!open && !editing && data.transcriptPreview !== null ? (
            <p
              data-testid={editIds.transcriptPreview}
              className="m-0 max-w-[860px] rounded-control border border-dashed border-edge px-3 py-2 text-[length:var(--text-sm)] text-ink-muted"
            >
              {`Collapsed: transcripts are long. ${transcriptOpening(data.transcriptPreview)}`}
            </p>
          ) : null}
          {open || editing ? (
            <TranscriptBody
              project={project}
              meetingKey={meetingKey}
              editing={editing}
              onClose={() => setEditing(false)}
            />
          ) : null}
        </section>
      ) : null}
    </div>
  );
};
