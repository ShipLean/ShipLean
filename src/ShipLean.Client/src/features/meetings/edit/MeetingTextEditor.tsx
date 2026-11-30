import { useState } from 'react';
import { Dialog } from '../../../components/Dialog';
import { useTouchShell } from '../../../touch/useTouchShell';
import { useUpdateMeeting } from '../hooks/useUpdateMeeting';
import { meetingsEditTestIds as ids } from '../editTestIds';

export const OVERWRITE_WARNING = "This can't be undone. The old text is gone for good.";
export const CONFLICT_MESSAGE =
  'Someone else changed this meeting. The latest version is loaded: check it and edit again.';

export type MeetingTextField = 'transcript' | 'summary';

const fieldIds = {
  transcript: {
    edit: ids.transcriptEdit,
    input: ids.transcriptInput,
    save: ids.transcriptSave,
    cancel: ids.transcriptCancel,
  },
  summary: {
    edit: ids.summaryEdit,
    input: ids.summaryInput,
    save: ids.summarySave,
    cancel: ids.summaryCancel,
  },
} as const;

const buttonClass =
  'cursor-pointer rounded-control border border-edge bg-panel px-3 py-1 text-[length:var(--text-sm)]';
const primaryClass =
  'cursor-pointer rounded-control border border-edge bg-signal px-3 py-1 text-[length:var(--text-sm)] text-signal-ink disabled:opacity-50';

export interface MeetingTextEditorProps {
  projectId: string;
  meetingKey: string;
  field: MeetingTextField;
  /** The text now: the editor starts from it. */
  text: string;
  /** The revision the text was read at; the PATCH sends it back. */
  revision: number;
  monospace?: boolean;
}

// Edits the transcript or the summary of a meeting. Saving asks first, behind a dialog that cannot be skipped: the
// edit is a hard overwrite (D5). A stale revision tells the user and leaves the refetched text to show.
export function MeetingTextEditor({
  projectId,
  meetingKey,
  field,
  text,
  revision,
  monospace,
}: MeetingTextEditorProps) {
  const { touch } = useTouchShell();
  const update = useUpdateMeeting(projectId, meetingKey);
  const [editing, setEditing] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [draft, setDraft] = useState(text);
  const [conflict, setConflict] = useState<string | null>(null);
  const own = fieldIds[field];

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
          setEditing(false);
          setConflict(result.kind === 'conflict' ? CONFLICT_MESSAGE : null);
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
      className={primaryClass}
      onClick={confirm}
    >
      Overwrite
    </button>
  );

  return (
    <div className="grid gap-2">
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
      {editing ? (
        <>
          <textarea
            data-testid={own.input}
            aria-label={field === 'transcript' ? 'Transcript' : 'Summary'}
            rows={12}
            value={draft}
            className={`w-full rounded-control border border-edge bg-sunken p-2 text-ink ${monospace ? 'font-[family-name:var(--font-mono)]' : ''}`}
            onChange={(event) => setDraft(event.target.value)}
          />
          <div className="flex gap-2">
            <button
              type="button"
              data-testid={own.save}
              className={primaryClass}
              onClick={() => setConfirming(true)}
            >
              Save
            </button>
            <button
              type="button"
              data-testid={own.cancel}
              className={buttonClass}
              onClick={() => setEditing(false)}
            >
              Cancel
            </button>
          </div>
        </>
      ) : (
        <div>
          <button
            type="button"
            data-testid={own.edit}
            className={buttonClass}
            onClick={() => {
              setDraft(text);
              setConflict(null);
              update.reset();
              setEditing(true);
            }}
          >
            Edit
          </button>
        </div>
      )}
      {confirming ? (
        <Dialog
          title={field === 'transcript' ? 'Overwrite the transcript?' : 'Overwrite the summary?'}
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
          <p data-testid={ids.warningText} className="m-0">
            {OVERWRITE_WARNING}
          </p>
        </Dialog>
      ) : null}
    </div>
  );
}
