import { useState, type FormEvent } from 'react';
import {
  meetingSourceLabels,
  meetingSources,
  type MeetingDto,
  type MeetingSource,
} from '@shiplean/core/api/meetings';
import { Dialog } from '../../../components/Dialog';
import { useTouchShell } from '../../../touch/useTouchShell';
import { CONFLICT_MESSAGE } from '../edit/MeetingTextEditor';
import { useUpdateMeeting } from '../hooks/useUpdateMeeting';
import { meetingsViewTestIds as ids } from '../viewTestIds';

const fieldClass = 'field w-full min-w-0 touch:h-10';

function snapshot(meeting: MeetingDto) {
  return {
    revision: meeting.revision,
    title: meeting.title,
    date: meeting.startedDate,
    time: meeting.startedTime,
    duration: meeting.durationMinutes?.toString() ?? '',
    source: (meeting.source ?? '') as MeetingSource | '',
    externalId: meeting.externalId ?? '',
  };
}

// Edit details: title, start (a date and a time as the viewer reads them; the server reads them in the viewer's zone, so the
// browser never builds an instant), duration, source (None, Plaud, ScribeWorks or Other) and external ID. Saves the revision it opened at and only what changed (nothing changed: no request); a stale one is answered with a message and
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
  // What the dialog opened with, revision included: a refetch under the open dialog never moves it, so a save is judged against what
  // the person saw (a newer revision is a 409), and only what they changed is sent.
  const [base, setBase] = useState(() => snapshot(meeting));
  const [title, setTitle] = useState(base.title);
  const [date, setDate] = useState(base.date);
  const [time, setTime] = useState(base.time);
  const [duration, setDuration] = useState(base.duration);
  const [source, setSource] = useState(base.source);
  const [externalId, setExternalId] = useState(base.externalId);
  const [conflict, setConflict] = useState<string | null>(null);
  // The revision a save was refused at: once the reload brings a newer one the dialog opens afresh on the latest values.
  const [conflictAt, setConflictAt] = useState<number | null>(null);
  if (conflictAt !== null && meeting.revision !== conflictAt) {
    const latest = snapshot(meeting);
    setConflictAt(null);
    setBase(latest);
    setTitle(latest.title);
    setDate(latest.date);
    setTime(latest.time);
    setDuration(latest.duration);
    setSource(latest.source);
    setExternalId(latest.externalId);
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
    const newTitle = title.trim();
    const newExternalId = externalId.trim();
    const startChanged = date !== base.date || time !== base.time;
    const changes = {
      title: newTitle !== base.title ? newTitle : null,
      startedLocalDate: startChanged ? date : null,
      startedLocalTime: startChanged ? time : null,
      durationMinutes: duration.trim() !== base.duration ? minutes : null,
      source: source !== base.source ? source : null,
      externalId: newExternalId !== base.externalId ? newExternalId : null,
    };
    if (Object.values(changes).every((value) => value === null)) {
      onClose();
      return;
    }
    update.mutate(
      {
        revision: base.revision,
        startedAt: null,
        ...changes,
        summary: null,
        transcript: null,
        attendees: null,
      },
      {
        onSuccess: (result) => {
          if (result.kind === 'conflict') {
            setConflict(CONFLICT_MESSAGE);
            setConflictAt(base.revision);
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
            <select
              data-testid={ids.detailsSource}
              className={fieldClass}
              value={source}
              onChange={(event) => setSource(event.target.value as MeetingSource | '')}
            >
              <option value="">None</option>
              {meetingSources.map((value) => (
                <option key={value} value={value}>
                  {meetingSourceLabels[value]}
                </option>
              ))}
            </select>
          </label>
        </div>
        <label className="grid gap-1 text-[length:var(--text-sm)]">
          <span className="font-semibold">External ID</span>
          <input
            data-testid={ids.detailsExternalId}
            className={`${fieldClass} font-[family-name:var(--font-mono)]`}
            value={externalId}
            placeholder="Its ID in the tool it came from"
            onChange={(event) => setExternalId(event.target.value)}
          />
        </label>
      </form>
    </Dialog>
  );
}
