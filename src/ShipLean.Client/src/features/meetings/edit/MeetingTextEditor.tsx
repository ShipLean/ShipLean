import { useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { fetchMe, meKey } from '../../../queries/shared';
import { Dialog } from '../../../components/Dialog';
import { useTouchShell } from '../../../touch/useTouchShell';
import { meetingsEditTestIds as ids } from '../editTestIds';
import { useUpdateMeeting } from '../hooks/useUpdateMeeting';
import { changedLines, REDACTED } from './transcriptText';

export const OVERWRITE_WARNING = "This can't be undone. The old text is gone for good.";
export const CONFLICT_MESSAGE =
  'Someone else changed this meeting. The latest version is loaded: check it and edit again.';

export type MeetingTextField = 'transcript' | 'summary';

const fieldIds = {
  transcript: {
    input: ids.transcriptInput,
    save: ids.transcriptSave,
    cancel: ids.transcriptCancel,
  },
  summary: { input: ids.summaryInput, save: ids.summarySave, cancel: ids.summaryCancel },
} as const;

const buttonClass =
  'cursor-pointer rounded-control border border-edge bg-panel px-3 py-1 text-[length:var(--text-sm)] touch:min-h-(--touch-target)';
const primaryClass =
  'cursor-pointer rounded-control border border-edge bg-signal px-3 py-1 text-[length:var(--text-sm)] text-signal-ink disabled:opacity-50 touch:min-h-(--touch-target)';
const dangerClass =
  'cursor-pointer rounded-control border border-transparent bg-alert px-3 py-1 text-[length:var(--text-sm)] text-white disabled:opacity-50 touch:min-h-(--touch-target)';

export interface MeetingTextEditorProps {
  projectId: string;
  meetingKey: string;
  field: MeetingTextField;
  /** The text now: the editor starts from it. */
  text: string;
  /** The revision the text was read at; the PATCH sends it back. */
  revision: number;
  /** Called when the editor closes, after a save or a cancel. */
  onClose: () => void;
}

// The open editor for the transcript or the summary. Save asks first, behind a dialog that cannot be skipped: the edit
// is a hard overwrite (D5), and the dialog shows the change, worked out here and never sent or stored (D22). The
// transcript also has Redact selection (D21). A stale revision tells the user and leaves the refetched text to show.
export function MeetingTextEditor({
  projectId,
  meetingKey,
  field,
  text,
  revision,
  onClose,
}: MeetingTextEditorProps) {
  const { touch } = useTouchShell();
  const update = useUpdateMeeting(projectId, meetingKey);
  const me = useQuery({ queryKey: meKey, queryFn: fetchMe });
  const area = useRef<HTMLTextAreaElement>(null);
  const [confirming, setConfirming] = useState(false);
  const [draft, setDraft] = useState(text);
  const [selected, setSelected] = useState('');
  const [conflict, setConflict] = useState<string | null>(null);
  // The revision a save was refused at. Once the refetch brings a newer one, the draft is replaced by the latest text.
  const [conflictAt, setConflictAt] = useState<number | null>(null);
  if (conflictAt !== null && revision !== conflictAt) {
    setConflictAt(null);
    setDraft(text);
    setSelected('');
  }
  const own = fieldIds[field];
  const noun = field === 'transcript' ? 'transcript' : 'summary';

  const trackSelection = () => {
    const box = area.current;
    if (box) setSelected(draft.slice(box.selectionStart, box.selectionEnd));
  };
  const redact = () => {
    const box = area.current;
    if (!box || box.selectionStart === box.selectionEnd) return;
    const { selectionStart: from, selectionEnd: to } = box;
    setDraft(draft.slice(0, from) + REDACTED + draft.slice(to));
    setSelected('');
  };

  const confirm = () =>
    update.mutate(
      {
        revision,
        title: null,
        startedAt: null,
        durationMinutes: null,
        source: null,
        attendees: null,
        summary: field === 'summary' ? draft : null,
        transcript: field === 'transcript' ? draft : null,
      },
      {
        onSuccess: (result) => {
          setConfirming(false);
          if (result.kind === 'conflict') {
            setConflict(CONFLICT_MESSAGE);
            setConflictAt(revision);
          } else onClose();
        },
        onError: () => setConfirming(false),
      },
    );

  const cancelWarning = () => setConfirming(false);
  const overwrite = (
    <button
      type="button"
      data-testid={ids.warningConfirm}
      disabled={update.isPending}
      className={dangerClass}
      onClick={confirm}
    >
      {`Overwrite ${noun}`}
    </button>
  );
  const changes = confirming ? changedLines(text, draft) : [];

  return (
    <div className="grid max-w-[860px] gap-2">
      {conflict ? (
        <p role="alert" data-testid={ids.conflictMessage} className="m-0 text-caution">
          {conflict}
        </p>
      ) : null}
      {update.isError ? (
        <p role="alert" data-testid={ids.saveError} className="m-0 text-caution">
          {update.error.message}
        </p>
      ) : null}
      <div
        data-testid={ids.editWarningBox}
        className="flex gap-2 rounded-control border border-alert bg-sunken px-3 py-2 text-[length:var(--text-sm)]"
      >
        <span className="font-bold text-alert">!</span>
        <span>
          <b>{`Saving overwrites the ${noun}.`}</b>
          {` The old text isn't kept anywhere: not in history, search or the backups ShipLean controls. History records only that you edited it.`}
          {field === 'transcript' ? ' Select text and press Redact, or edit freely.' : ''}
        </span>
      </div>
      <textarea
        ref={area}
        data-testid={own.input}
        aria-label={field === 'transcript' ? 'Transcript' : 'Summary (Markdown)'}
        rows={field === 'transcript' ? 14 : 8}
        spellCheck={false}
        value={draft}
        className={`w-full rounded-control border border-edge bg-sunken p-2 text-ink ${field === 'transcript' ? 'font-[family-name:var(--font-mono)] text-[length:var(--text-xs)]' : ''}`}
        onChange={(event) => setDraft(event.target.value)}
        onSelect={trackSelection}
      />
      <div className="flex flex-wrap items-center gap-2">
        {field === 'transcript' ? (
          <>
            <button
              type="button"
              data-testid={ids.redactSelection}
              title={`Replace the selected text with ${REDACTED}`}
              className={buttonClass}
              onClick={redact}
            >
              Redact selection
            </button>
            <span
              data-testid={ids.selectionInfo}
              className="text-[length:var(--text-xs)] text-ink-muted"
            >
              {selected ? `Selected: “${selected}”` : 'Nothing selected'}
            </span>
          </>
        ) : (
          <span className="text-[length:var(--text-xs)] text-ink-muted">
            Markdown. Saving overwrites the old summary for good.
          </span>
        )}
        <span className="flex-1" />
        <button type="button" data-testid={own.cancel} className={buttonClass} onClick={onClose}>
          Cancel
        </button>
        <button
          type="button"
          data-testid={own.save}
          className={primaryClass}
          onClick={() => setConfirming(true)}
        >
          {`Save ${noun}…`}
        </button>
      </div>
      {confirming ? (
        <Dialog
          title={`Overwrite the ${noun}?`}
          onClose={cancelWarning}
          testId={ids.warningDialog}
          primaryAction={overwrite}
          footer={
            touch ? undefined : (
              <>
                <span className="flex-1" />
                <button
                  type="button"
                  data-testid={ids.warningCancel}
                  className={buttonClass}
                  onClick={cancelWarning}
                >
                  Cancel
                </button>
                {overwrite}
              </>
            )
          }
        >
          <div className="grid gap-3">
            <p
              data-testid={ids.warningText}
              className="m-0 text-[length:var(--text-md)] font-semibold"
            >
              {OVERWRITE_WARNING}
            </p>
            <div
              data-testid={ids.warningDiff}
              className="grid gap-1 overflow-x-auto rounded-control border border-edge bg-sunken px-2 py-1 font-[family-name:var(--font-mono)] text-[length:var(--text-xs)]"
            >
              {changes.slice(0, 3).map((change, index) => (
                <div key={index} className="whitespace-pre-wrap break-words">
                  {change.before}
                  {change.removed ? <del className="text-alert">{change.removed}</del> : null}{' '}
                  {change.added ? (
                    <ins className="text-good no-underline">{change.added}</ins>
                  ) : null}
                  {change.after}
                </div>
              ))}
            </div>
            <ul className="m-0 grid gap-1 pl-5 text-[length:var(--text-sm)]">
              <li data-testid={ids.warningCount}>
                {`${changes.length} ${changes.length === 1 ? 'change' : 'changes'} in ${changes.length} ${changes.length === 1 ? 'line' : 'lines'}. Nobody can see or restore the text you removed: not you, not an admin, not an agent.`}
              </li>
              <li>
                {'History will say '}
                <b>{`${me.data?.name ?? 'you'} edited the ${noun}`}</b>
                {' and when, not what changed.'}
              </li>
              <li>{'Older ShipLean backups keep it until they age out.'}</li>
            </ul>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
