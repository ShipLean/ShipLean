import { useState, type FormEvent } from 'react';
import type { MeetingDto } from '@shiplean/core/api/meetings';
import { Dialog } from '../../../components/Dialog';
import { useTouchShell } from '../../../touch/useTouchShell';
import { CONFLICT_MESSAGE } from '../edit/MeetingTextEditor';
import { useUpdateMeeting } from '../hooks/useUpdateMeeting';
import { meetingsViewTestIds as ids } from '../viewTestIds';

const fieldClass = 'field w-full min-w-0 touch:h-10';

// Edit details: title, start (a date and a time as the viewer reads them; the server reads them in the viewer's zone, so the
// browser never builds an instant), duration and source. Saves with the revision read; a stale one is answered with a message and
// the meeting reloaded under the dialog.
export function MeetingDetailsDialog({
  projectId,
  meeting,
  onClose,
}: {
  projectId: string;
  meeting: MeetingDto;
  onClose: () => void;
}) {
  const { touch } = useTouchShell();
  const update = useUpdateMeeting(projectId, meeting.key);
  const [title, setTitle] = useState(meeting.title);
  const [date, setDate] = useState(meeting.startedDate);
  const [time, setTime] = useState(meeting.startedTime);
  const [duration, setDuration] = useState(meeting.durationMinutes?.toString() ?? '');
  const [source, setSource] = useState(meeting.source ?? '');
  const [conflict, setConflict] = useState<string | null>(null);
  // The revision a save was refused at: once the reload brings a newer one the fields show the latest values again.
  const [conflictAt, setConflictAt] = useState<number | null>(null);
  if (conflictAt !== null && meeting.revision !== conflictAt) {
    setConflictAt(null);
    setTitle(meeting.title);
    setDate(meeting.startedDate);
    setTime(meeting.startedTime);
    setDuration(meeting.durationMinutes?.toString() ?? '');
    setSource(meeting.source ?? '');
  }

  const minutes = duration.trim() === '' ? null : Number(duration);
  const valid =
    title.trim() !== '' &&
    date !== '' &&
    time !== '' &&
    (minutes === null || (Number.isInteger(minutes) && minutes > 0));

  const save = () => {
    if (!valid || update.isPending) return;
    setConflict(null);
    update.mutate(
      {
        revision: meeting.revision,
        title: title.trim(),
        startedAt: null,
        startedLocalDate: date,
        startedLocalTime: time,
        durationMinutes: minutes,
        source: source.trim() === '' ? null : source.trim(),
        summary: null,
        transcript: null,
        attendees: null,
      },
      {
        onSuccess: (result) => {
          if (result.kind === 'conflict') {
            setConflict(CONFLICT_MESSAGE);
            setConflictAt(meeting.revision);
          } else onClose();
        },
      },
    );
  };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    save();
  };

  const saveButton = (
    <button
      type="submit"
      form="meeting-details-form"
      data-testid={ids.detailsSave}
      disabled={!valid || update.isPending}
      className="btn-signal touch:h-(--touch-target)"
    >
      Save
    </button>
  );
  return (
    <Dialog
      title="Edit details"
      testId={ids.detailsDialog}
      onClose={onClose}
      primaryAction={saveButton}
      footer={
        touch ? undefined : (
          <>
            <span className="flex-1" />
            <button
              type="button"
              data-testid={ids.detailsCancel}
              className="btn-ghost"
              onClick={onClose}
            >
              Cancel
            </button>
            {saveButton}
          </>
        )
      }
    >
      <form id="meeting-details-form" className="grid gap-3" onSubmit={submit}>
        {conflict ? (
          <p role="alert" data-testid={ids.detailsConflict} className="m-0 text-caution">
            {conflict}
          </p>
        ) : null}
        {update.isError ? (
          <p role="alert" data-testid={ids.detailsError} className="m-0 text-caution">
            {update.error.message}
          </p>
        ) : null}
        <label className="grid gap-1 text-[length:var(--text-sm)]">
          <span className="font-semibold">Title</span>
          <input
            data-testid={ids.detailsTitle}
            className={fieldClass}
            value={title}
            onChange={(event) => setTitle(event.target.value)}
          />
        </label>
        <div className="grid grid-cols-2 gap-3">
          <label className="grid gap-1 text-[length:var(--text-sm)]">
            <span className="font-semibold">Date</span>
            <input
              data-testid={ids.detailsDate}
              type="date"
              className={fieldClass}
              value={date}
              onChange={(event) => setDate(event.target.value)}
            />
          </label>
          <label className="grid gap-1 text-[length:var(--text-sm)]">
            <span className="font-semibold">Start time</span>
            <input
              data-testid={ids.detailsTime}
              type="time"
              className={fieldClass}
              value={time}
              onChange={(event) => setTime(event.target.value)}
            />
          </label>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <label className="grid gap-1 text-[length:var(--text-sm)]">
            <span className="font-semibold">Duration (minutes)</span>
            <input
              data-testid={ids.detailsDuration}
              type="number"
              min={1}
              step={1}
              inputMode="numeric"
              className={fieldClass}
              value={duration}
              onChange={(event) => setDuration(event.target.value)}
            />
          </label>
          <label className="grid gap-1 text-[length:var(--text-sm)]">
            <span className="font-semibold">Source</span>
            <input
              data-testid={ids.detailsSource}
              className={fieldClass}
              value={source}
              onChange={(event) => setSource(event.target.value)}
            />
          </label>
        </div>
      </form>
    </Dialog>
  );
}
