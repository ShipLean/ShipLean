import { useEffect, useId, useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { ApiRequestError } from '@shiplean/core/api/client';
import { meKey } from '@shiplean/core/api/me';
import type { ProjectDto } from '@shiplean/core/api/projects';
import {
  getRitual,
  type RitualFormDto,
  type RitualPut,
  type RitualSchedule,
} from '@shiplean/core/api/rituals';
import { Avatar } from '../../../components/Avatar';
import { fetchMe } from '../../../queries/shared';
import { routePath } from '../../../routes';
import { useUnsavedGuard } from '../../workItem/form/useUnsavedGuard';
import { RitualsHeader } from '../parts/RitualsHeader';
import { SchedulePicker } from '../picker/SchedulePicker';
import {
  ritualKeys,
  useCreateRitual,
  useRitualForm,
  useUpdateRitual,
  type RitualStarterId,
} from '../ritualQueries';
import { ritualsTestIds as ids } from '../testIds';
import { ritualStarters } from './ritualStarters';
import { useSchedulePreview } from './useSchedulePreview';

type Field = 'name' | 'prompt' | 'schedule' | 'connectionId';
type FieldErrors = Partial<Record<Field, string>>;
const fields: readonly string[] = ['name', 'prompt', 'schedule', 'connectionId'] satisfies Field[];

interface Values {
  name: string;
  prompt: string;
  schedule: RitualSchedule;
  /** '' is the project's connection. */
  connectionId: string;
}

// What a new ritual starts as when no starter is chosen: every day at 09:00 in the person's zone.
const blankSchedule: RitualSchedule = {
  kind: 'everyDay',
  time: '09:00',
  days: null,
  dayOfMonth: null,
  everyHours: null,
  cron: null,
};

function initialValues(data: RitualFormDto, starter: RitualStarterId | undefined): Values {
  if (data.ritual !== null) {
    const { name, prompt, schedule, connectionId } = data.ritual;
    return { name, prompt, schedule, connectionId: connectionId ?? '' };
  }
  const chosen = starter === undefined ? undefined : ritualStarters[starter];
  return {
    name: chosen?.name ?? '',
    prompt: chosen?.prompt ?? '',
    schedule: chosen?.schedule ?? blankSchedule,
    connectionId: '',
  };
}

function failureOf(error: unknown): { field: Field | undefined; message: string } {
  if (!(error instanceof ApiRequestError)) {
    return { field: undefined, message: 'The ritual could not be saved. Try again.' };
  }
  const body = error.body as { field?: unknown } | undefined;
  const field = fields.find((name) => name === body?.field) as Field | undefined;
  return { field, message: error.message };
}

const labelClass =
  'text-[length:var(--text-sm)] font-semibold text-ink touch:text-[length:var(--text-md)]';
const inputClass = 'field w-full touch:text-[length:var(--text-input-touch)]';

// The new and edit form (design/screens/ritual-form.light.png): the fields in a card and a rail that shows what the schedule
// will do. The header's Cancel and Save are `actions`. It runs edge to edge, so the body adds its own gutter.
export function RitualForm({
  project,
  ritualId,
  starter,
}: {
  project: ProjectDto;
  ritualId: string | undefined;
  starter: RitualStarterId | undefined;
}) {
  const form = useRitualForm(project.id, ritualId);
  const title = ritualId === undefined ? 'New ritual' : 'Edit ritual';
  const forbidden = form.error instanceof ApiRequestError && form.error.code === 'forbidden';

  let body: ReactNode;
  if (form.data !== undefined) {
    return (
      <LoadedForm
        key={`${ritualId ?? 'new'}:${starter ?? ''}`}
        project={project}
        ritualId={ritualId}
        starter={starter}
        data={form.data}
      />
    );
  }
  if (form.isError) {
    body = (
      <div
        data-testid={ids.formError}
        role="alert"
        className="m-4 grid justify-items-start gap-2 text-[length:var(--text-md)] touch:m-3"
      >
        {forbidden ? (
          <p className="m-0">Only project admins can change rituals.</p>
        ) : (
          <>
            <p className="m-0">The form could not be loaded.</p>
            <button
              type="button"
              data-testid={ids.formRetry}
              className="btn"
              onClick={() => void form.refetch()}
            >
              Try again
            </button>
          </>
        )}
      </div>
    );
  } else {
    body = (
      <p
        data-testid={ids.formLoading}
        className="m-4 text-[length:var(--text-md)] text-ink-muted touch:m-3"
      >
        Loading…
      </p>
    );
  }
  return (
    <div
      data-testid={ids.form}
      data-project-id={project.id}
      data-ritual-id={ritualId}
      data-starter={starter}
    >
      <RitualsHeader title={title} />
      {body}
    </div>
  );
}

function LoadedForm({
  project,
  ritualId,
  starter,
  data,
}: {
  project: ProjectDto;
  ritualId: string | undefined;
  starter: RitualStarterId | undefined;
  data: RitualFormDto;
}) {
  const navigate = useNavigate();
  const [initial] = useState(() => initialValues(data, starter));
  const [name, setName] = useState(initial.name);
  const [prompt, setPrompt] = useState(initial.prompt);
  const [schedule, setSchedule] = useState(initial.schedule);
  const [connectionId, setConnectionId] = useState(initial.connectionId);
  const [errors, setErrors] = useState<FieldErrors>({});
  const [saveError, setSaveError] = useState<string | null>(null);
  // Where the form goes next. Set after a save or Cancel: the form is no longer dirty, then the navigation runs.
  const [exit, setExit] = useState<string | null>(null);
  const create = useCreateRitual(project.id);
  const update = useUpdateRitual(project.id, ritualId ?? '');
  const preview = useSchedulePreview(project.id, schedule);

  const dirty =
    name !== initial.name ||
    prompt !== initial.prompt ||
    connectionId !== initial.connectionId ||
    JSON.stringify(schedule) !== JSON.stringify(initial.schedule);
  useUnsavedGuard(dirty && exit === null);
  useEffect(() => {
    if (exit !== null) void navigate(exit);
  }, [exit, navigate]);

  const saving = create.isPending || update.isPending;
  const scheduleError = errors.schedule ?? preview.error;
  const canSave =
    name.trim() !== '' &&
    prompt.trim() !== '' &&
    preview.error === null &&
    exit === null &&
    !saving;
  const isNew = ritualId === undefined;
  const back = isNew
    ? routePath('rituals', { key: project.key })
    : routePath('ritual', { key: project.key, ritualId });

  const edit = (field: Field) => setErrors((last) => ({ ...last, [field]: undefined }));

  async function save() {
    setErrors({});
    setSaveError(null);
    const put: RitualPut = {
      name: name.trim(),
      prompt,
      schedule,
      connectionId: connectionId === '' ? null : connectionId,
      enabled: data.ritual?.enabled ?? true,
    };
    try {
      if (isNew) {
        const created = await create.mutateAsync(put);
        setExit(routePath('ritual', { key: project.key, ritualId: created.id }));
      } else {
        await update.mutateAsync(put);
        setExit(back);
      }
    } catch (error) {
      const { field, message } = failureOf(error);
      if (field === undefined) setSaveError(message);
      else setErrors({ [field]: message });
    }
  }

  const nameId = useId();
  const promptId = useId();
  const connectionFieldId = useId();
  const defaultName =
    data.defaultConnectionName === null
      ? 'Project default'
      : `Project default (${data.defaultConnectionName})`;

  return (
    <div
      data-testid={ids.form}
      data-project-id={project.id}
      data-ritual-id={ritualId}
      data-starter={starter}
    >
      <RitualsHeader
        title={isNew ? 'New ritual' : 'Edit ritual'}
        actions={
          <>
            <button
              type="button"
              data-testid={ids.formCancel}
              className="btn"
              onClick={() => setExit(back)}
            >
              Cancel
            </button>
            <button
              type="button"
              data-testid={ids.formSave}
              className="btn-signal touch:min-h-(--touch-target)"
              disabled={!canSave}
              onClick={() => void save()}
            >
              {isNew ? 'Save and turn on' : 'Save'}
            </button>
          </>
        }
      />
      <div className="grid grid-cols-[minmax(0,1fr)_268px] touch:grid-cols-1">
        <div className="min-w-0 p-4 touch:p-3">
          {saveError === null ? null : (
            <p
              data-testid={ids.formSaveError}
              role="alert"
              className="m-0 mb-3 rounded-control border border-alert px-3 py-2 text-[length:var(--text-md)] text-alert"
            >
              {saveError}
            </p>
          )}
          <div className="grid gap-4 rounded-panel border border-edge bg-panel p-4 touch:gap-5 touch:p-3">
            <div className="grid gap-[5px] touch:gap-1.5">
              <label htmlFor={nameId} className={labelClass}>
                Name
              </label>
              <input
                id={nameId}
                data-testid={ids.formName}
                className={`${inputClass} max-w-[420px]`}
                maxLength={200}
                value={name}
                onChange={(event) => {
                  setName(event.target.value);
                  edit('name');
                }}
              />
              <FieldError message={errors.name} />
            </div>
            <div className="grid gap-[5px] touch:gap-1.5">
              <span className={labelClass}>Schedule</span>
              <SchedulePicker
                value={schedule}
                onChange={(next) => {
                  setSchedule(next);
                  edit('schedule');
                }}
                zoneLabel={data.zoneLabel}
                error={scheduleError}
              />
            </div>
            <div className="grid gap-[5px] touch:gap-1.5">
              <label htmlFor={promptId} className={labelClass}>
                Prompt
              </label>
              <textarea
                id={promptId}
                data-testid={ids.formPrompt}
                rows={11}
                className={`${inputClass} h-auto min-h-0 resize-y py-2 font-mono leading-normal touch:min-h-[220px]`}
                maxLength={20000}
                value={prompt}
                onChange={(event) => {
                  setPrompt(event.target.value);
                  edit('prompt');
                }}
              />
              <FieldError message={errors.prompt} />
              <p className="m-0 text-[length:var(--text-xs)] leading-normal text-ink-muted touch:text-[length:var(--text-sm)]">
                Markdown, up to 20,000 characters. The agent also gets the project’s repository and
                base branch. Its last message is what people see on the run, so say what it should
                contain.
              </p>
            </div>
            <div className="grid gap-[5px] touch:gap-1.5">
              <label htmlFor={connectionFieldId} className={labelClass}>
                Agent connection
              </label>
              <select
                id={connectionFieldId}
                data-testid={ids.formConnection}
                className={`field w-fit max-w-full touch:w-full touch:max-w-[360px] touch:text-[length:var(--text-input-touch)]`}
                value={connectionId}
                onChange={(event) => {
                  setConnectionId(event.target.value);
                  edit('connectionId');
                }}
              >
                <option value="">{defaultName}</option>
                {data.connections.map((connection) => (
                  <option key={connection.id} value={connection.id}>
                    {connection.name}
                  </option>
                ))}
              </select>
              <FieldError message={errors.connectionId} />
            </div>
          </div>
        </div>
        <Rail projectId={project.id} ritualId={ritualId} preview={preview} />
      </div>
    </div>
  );
}

function FieldError({ message }: { message: string | undefined }) {
  if (message === undefined) return null;
  return (
    <p
      data-testid={ids.fieldError}
      role="alert"
      className="m-0 text-[length:var(--text-sm)] text-alert"
    >
      {message}
    </p>
  );
}

const railHeading =
  'm-0 text-[length:var(--text-2xs)] font-semibold tracking-[0.05em] text-ink-muted uppercase touch:text-[length:var(--text-xs)] touch:tracking-[0.06em]';
const railText = 'text-[length:var(--text-sm)] touch:text-[length:var(--text-md)]';

function Rail({
  projectId,
  ritualId,
  preview,
}: {
  projectId: string;
  ritualId: string | undefined;
  preview: ReturnType<typeof useSchedulePreview>;
}) {
  const me = useQuery({ queryKey: meKey, queryFn: fetchMe }).data;
  const ritual = useQuery({
    queryKey: ritualKeys.one(projectId, ritualId ?? ''),
    queryFn: () => getRitual(projectId, ritualId ?? ''),
    enabled: ritualId !== undefined,
  }).data;
  // Saving makes the ritual run as the person saving (D12): say so when it ran as someone else.
  const runsAs =
    ritual !== undefined && me !== undefined && ritual.runsAs.id !== me.id ? ritual.runsAs : null;
  const { preview: good } = preview;

  return (
    <aside className="grid content-start gap-[18px] border-l border-edge p-4 touch:gap-5 touch:border-t touch:border-l-0 touch:p-3">
      <section data-testid={ids.railSchedule} className="grid gap-[5px] touch:gap-2">
        <h2 className={railHeading}>What you’ll get</h2>
        {good === null ? (
          <p className={`m-0 ${railText} text-ink-muted`}>
            {preview.error === null
              ? 'Checking the schedule…'
              : 'Fix the schedule to see its next runs.'}
          </p>
        ) : (
          <>
            <p data-testid={ids.previewText} className={`m-0 ${railText} font-semibold text-ink`}>
              {good.text}
            </p>
            <p data-testid={ids.previewCron} className={`m-0 ${railText} text-ink-muted`}>
              Saved as <code className="font-mono text-[length:var(--text-sm)]">{good.cron}</code>{' '}
              UTC
            </p>
            <h2 className={`${railHeading} mt-4 mb-[5px] touch:mt-3 touch:mb-0`}>Next 5 runs</h2>
            <ul className="m-0 grid list-none p-0">
              {good.nextRuns.map((run) => (
                <li
                  key={run.at}
                  data-testid={ids.previewNextRun}
                  className="flex items-baseline justify-between gap-2 border-b border-edge/50 py-[3px] text-[length:var(--text-sm)] last:border-b-0 touch:border-edge touch:py-1.5"
                >
                  <span>{run.label}</span>
                  <span className="font-mono text-[length:var(--text-xs)] text-ink-muted">
                    {run.utcLabel}
                  </span>
                </li>
              ))}
            </ul>
          </>
        )}
        {preview.failed ? (
          <div
            data-testid={ids.previewError}
            role="alert"
            className="grid justify-items-start gap-2 text-[length:var(--text-md)] text-alert"
          >
            <span>The next runs could not be loaded.</span>
            <button
              type="button"
              data-testid={ids.previewRetry}
              className="btn"
              onClick={preview.retry}
            >
              Try again
            </button>
          </div>
        ) : null}
      </section>
      <section data-testid={ids.railRunsAs} className="grid gap-[5px] touch:gap-2">
        <h2 className={railHeading}>Runs as</h2>
        <p className="m-0 flex items-center gap-2 text-[length:var(--text-sm)] text-ink touch:text-[length:var(--text-lg)]">
          {me === undefined ? null : (
            <Avatar
              name={me.name}
              initials={me.initials}
              avatarColour={me.avatarColour}
              photoUrl={me.photoUrl}
              size="lg"
            />
          )}
          <span>You</span>
        </p>
        {runsAs === null ? null : (
          <p className={`m-0 ${railText} text-ink`}>
            Saving makes this ritual run as you. It now runs as {runsAs.name}.
          </p>
        )}
        <p className={`m-0 ${railText} text-ink-muted`}>
          Runs start in your name, and stop if you leave the project. If the agent can change
          ShipLean, its changes show as the account it is signed in with.
        </p>
      </section>
    </aside>
  );
}
