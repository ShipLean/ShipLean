import { useState, type ReactNode } from 'react';
import { settingsTestIds as ids } from '../../testIds';
import { FieldError } from '../integrations/FieldError';
import { errorField } from '../integrations/model';
import { errorText } from '../model';
import { isCursor, isFormComplete, toPut, useCursorModels } from './cursorForm';
import {
  connectionTypes,
  type AgentConnectionPut,
  type CursorAuth,
  type CursorConnectionSettings,
} from './model';

const input =
  'h-7 w-full max-w-md rounded-control border border-edge bg-panel px-2 text-[length:var(--text-sm)] text-ink disabled:opacity-60';
const label = 'grid gap-1 text-[length:var(--text-sm)] font-medium text-ink';
const hint = 'font-normal text-ink-muted';

interface ConnectionFormProps {
  initial: AgentConnectionPut;
  submitLabel: string;
  pending: boolean;
  error: unknown;
  onSubmit: (put: AgentConnectionPut) => void;
  onCancel: () => void;
  /** Adding: the admin picks the type first. Editing: the type is fixed. */
  chooseType?: boolean;
  /** Editing a Cursor connection: its id (for the model list) and the saved key's ending. */
  saved?: { id: string; apiKeyLast4: string | null };
}

/** Adds or edits a connection: a Linear-compatible one has a name and receiver URL, a Cursor one its key and settings. A server error shows under the field it blames. */
export function ConnectionForm({
  initial,
  submitLabel,
  pending,
  error,
  onSubmit,
  onCancel,
  chooseType = false,
  saved,
}: ConnectionFormProps) {
  const [put, setPut] = useState(initial);
  const [replacingKey, setReplacingKey] = useState(saved === undefined);
  // Kept as typed so a cleared field stays empty while typing; the number is read on submit and the server blames a bad one.
  const [maxLiveText, setMaxLiveText] = useState(
    String(initial.cursor?.maxLiveSessionsPerProject ?? 5),
  );
  const blamed = errorField(error);
  const message = error ? errorText(error) : undefined;
  const cursorForm = isCursor(put.type);
  const shown = cursorForm ? cursorFields : ['name', 'receiverUrl'];
  const general = message !== undefined && !(blamed !== undefined && shown.includes(blamed));
  const underField = (field: string) => (
    <FieldError message={blamed === field ? message : undefined} testId={ids.agentsFieldError} />
  );
  const cursor = put.cursor;
  const setCursor = (change: Partial<CursorConnectionSettings>) =>
    setPut((p) => (p.cursor ? { ...p, cursor: { ...p.cursor, ...change } } : p));
  const models = useCursorModels(saved?.id);

  const name = (
    <label className={label}>
      Name
      <input
        data-testid={ids.agentsFormName}
        className={input}
        value={put.name}
        maxLength={80}
        autoComplete="off"
        disabled={pending}
        onChange={(e) => setPut((p) => ({ ...p, name: e.target.value }))}
      />
      {underField('name')}
    </label>
  );

  return (
    <div className="grid gap-3">
      {chooseType ? (
        <fieldset className="m-0 grid gap-1 border-0 p-0 text-[length:var(--text-sm)] text-ink">
          <legend className="p-0 font-medium">Type</legend>
          <div className="flex flex-wrap gap-x-6 gap-y-2">
            <Choice
              testId={ids.agentsTypeLinear}
              name="agent-type"
              checked={!cursorForm}
              disabled={pending}
              onChange={() => setPut((p) => ({ ...p, type: connectionTypes.linearCompatible }))}
              title="Linear-compatible webhook"
              text="Your own receiver, such as agent-relay."
            />
            <Choice
              testId={ids.agentsTypeCursor}
              name="agent-type"
              checked={cursorForm}
              disabled={pending}
              onChange={() =>
                setPut((p) => ({
                  ...p,
                  type: connectionTypes.cursorCloud,
                  cursor: p.cursor ?? initial.cursor ?? undefined,
                }))
              }
              title="Cursor cloud agent"
              text="Cursor runs the agent, on its cloud or your pool."
            />
          </div>
        </fieldset>
      ) : null}
      {name}
      {cursorForm && cursor ? (
        <>
          <div className={label}>
            API key
            {replacingKey ? (
              <input
                data-testid={ids.agentsFormKey}
                type="password"
                className={`${input} font-mono`}
                value={put.apiKey ?? ''}
                autoComplete="off"
                spellCheck={false}
                disabled={pending}
                onChange={(e) => setPut((p) => ({ ...p, apiKey: e.target.value }))}
              />
            ) : (
              <span className="flex items-center gap-2 font-normal">
                <span data-testid={ids.agentsFormKeySaved} className="font-mono text-ink">
                  {`•••• ${saved?.apiKeyLast4 ?? ''}`}
                </span>
                <button
                  type="button"
                  data-testid={ids.agentsFormKeyReplace}
                  className="btn-ghost"
                  disabled={pending}
                  onClick={() => setReplacingKey(true)}
                >
                  Replace key
                </button>
              </span>
            )}
            <span className={hint}>
              A Cursor team key with the agent scope. Stored encrypted; after saving only its last
              four show.
              {saved === undefined ? '' : ' Leave a replacement blank to keep the saved key.'}
            </span>
            {underField('apiKey')}
          </div>
          <fieldset className="m-0 grid gap-1 border-0 p-0 text-[length:var(--text-sm)] text-ink">
            <legend className="p-0 font-medium">Agents run as</legend>
            <AuthChoice
              testId={ids.agentsFormAuthPerson}
              value="serviceAccount"
              current={cursor.auth}
              disabled={pending}
              onPick={(auth) => setCursor({ auth })}
              title="The person who starts them"
              text="The key mints a one-hour token for that person's email. Everyone who starts agents must be a member of the Cursor team."
            />
            <AuthChoice
              testId={ids.agentsFormAuthKey}
              value="sharedKey"
              current={cursor.auth}
              disabled={pending}
              onPick={(auth) => setCursor({ auth })}
              title="The key's own account"
              text="Every agent runs as one Cursor account. For an install with one person."
            />
            {underField('cursor.auth')}
          </fieldset>
          <label className={label}>
            Self-hosted pool
            <input
              data-testid={ids.agentsFormPool}
              className={`${input} font-mono`}
              value={cursor.pool ?? ''}
              spellCheck={false}
              autoComplete="off"
              disabled={pending}
              onChange={(e) => setCursor({ pool: e.target.value })}
            />
            <span className={hint}>
              Leave empty to run on Cursor's cloud. A pool's workers reach ShipLean through a small
              relay, so ShipLean can stay on your private network.
            </span>
            {underField('cursor.pool')}
          </label>
          <label className={label}>
            Default model
            <select
              data-testid={ids.agentsFormModel}
              className={input}
              value={cursor.defaultModel ?? ''}
              disabled={pending || saved === undefined || models.data === undefined}
              onChange={(e) => setCursor({ defaultModel: e.target.value })}
            >
              <option value="">Cursor's default</option>
              {cursor.defaultModel !== null &&
              !models.data?.some((m) => m.id === cursor.defaultModel) ? (
                <option value={cursor.defaultModel}>{cursor.defaultModel}</option>
              ) : null}
              {models.data?.map((m) => (
                <option key={m.id} value={m.id}>
                  {m.id}
                </option>
              ))}
            </select>
            <span className={hint}>
              {saved === undefined
                ? "Pick from the key's models once the connection is saved."
                : "The key's models, from Cursor. A Send to agent action can pick another."}
            </span>
            {models.error ? (
              <span role="alert" className="font-normal text-alert">
                {errorText(models.error)}
              </span>
            ) : null}
            {underField('cursor.defaultModel')}
          </label>
          <label className={label}>
            ShipLean address for agents
            <input
              data-testid={ids.agentsFormAgentOrigin}
              className={`${input} font-mono`}
              value={cursor.agentOrigin ?? ''}
              placeholder="https://shiplean.example.com"
              spellCheck={false}
              autoComplete="off"
              disabled={pending}
              onChange={(e) => setCursor({ agentOrigin: e.target.value })}
            />
            <span className={hint}>
              Where agents reach ShipLean. Empty uses this instance's base URL.
            </span>
            {underField('cursor.agentOrigin')}
          </label>
          <fieldset className="m-0 grid gap-2 border-0 p-0 text-[length:var(--text-sm)] text-ink">
            <legend className="p-0 font-medium">Pull requests and demos</legend>
            <Check
              testId={ids.agentsFormAutoPr}
              checked={cursor.autoCreatePr}
              disabled={pending}
              onChange={(autoCreatePr) => setCursor({ autoCreatePr })}
              title="Cursor opens the pull request"
              text="Off: the agent opens it itself."
            />
            <Check
              testId={ids.agentsFormDemo}
              checked={cursor.demoCapable}
              disabled={pending}
              onChange={(demoCapable) => setCursor({ demoCapable })}
              title="The pool's image can record demos"
              text="It has ffmpeg and Python 3. Demo sessions are offered only when this is on."
            />
          </fieldset>
          <label className={label}>
            Live sessions per project
            <input
              data-testid={ids.agentsFormMaxLive}
              type="number"
              min={1}
              max={50}
              className={input}
              value={maxLiveText}
              disabled={pending}
              onChange={(e) => setMaxLiveText(e.target.value)}
            />
            <span className={hint}>
              Board automations and Start agent stop at this many live sessions in one project on
              this connection.
            </span>
            {underField('cursor.maxLiveSessionsPerProject')}
          </label>
        </>
      ) : (
        <label className={label}>
          Receiver URL
          <input
            data-testid={ids.agentsFormUrl}
            className={`${input} font-mono`}
            value={put.receiverUrl}
            spellCheck={false}
            autoComplete="off"
            disabled={pending}
            onChange={(e) => setPut((p) => ({ ...p, receiverUrl: e.target.value }))}
          />
          <span className={hint}>
            Where ShipLean sends the webhook. https, or http on localhost.
          </span>
          {underField('receiverUrl')}
        </label>
      )}
      {general ? (
        <p
          role="alert"
          data-testid={ids.agentsActionError}
          className="m-0 text-[length:var(--text-sm)] text-alert"
        >
          {message}
        </p>
      ) : null}
      <div className="flex items-center gap-2">
        <button
          type="button"
          data-testid={ids.agentsFormCancel}
          className="btn-ghost"
          disabled={pending}
          onClick={onCancel}
        >
          Cancel
        </button>
        <button
          type="button"
          data-testid={ids.agentsFormSave}
          className="btn-signal"
          disabled={pending || !isFormComplete(put, saved === undefined)}
          onClick={() => {
            const sent = replacingKey ? put : { ...put, apiKey: null };
            onSubmit(
              toPut(
                sent.cursor
                  ? {
                      ...sent,
                      cursor: { ...sent.cursor, maxLiveSessionsPerProject: Number(maxLiveText) },
                    }
                  : sent,
              ),
            );
          }}
        >
          {submitLabel}
        </button>
      </div>
    </div>
  );
}

const cursorFields = [
  'name',
  'apiKey',
  'cursor.auth',
  'cursor.pool',
  'cursor.defaultModel',
  'cursor.agentOrigin',
  'cursor.maxLiveSessionsPerProject',
];

function Choice({
  testId,
  name,
  checked,
  disabled,
  onChange,
  title,
  text,
}: {
  testId: string;
  name: string;
  checked: boolean;
  disabled: boolean;
  onChange: () => void;
  title: string;
  text: string;
}): ReactNode {
  return (
    <label className="grid gap-0.5">
      <span className="flex items-center gap-2">
        <input
          type="radio"
          name={name}
          data-testid={testId}
          checked={checked}
          disabled={disabled}
          onChange={onChange}
        />
        {title}
      </span>
      <span className={`${hint} pl-6`}>{text}</span>
    </label>
  );
}

function AuthChoice({
  value,
  current,
  onPick,
  ...rest
}: {
  testId: string;
  value: CursorAuth;
  current: CursorAuth;
  disabled: boolean;
  onPick: (auth: CursorAuth) => void;
  title: string;
  text: string;
}) {
  return (
    <Choice
      {...rest}
      name="cursor-auth"
      checked={current === value}
      onChange={() => onPick(value)}
    />
  );
}

function Check({
  testId,
  checked,
  disabled,
  onChange,
  title,
  text,
}: {
  testId: string;
  checked: boolean;
  disabled: boolean;
  onChange: (checked: boolean) => void;
  title: string;
  text: string;
}) {
  return (
    <label className="grid gap-0.5">
      <span className="flex items-center gap-2">
        <input
          type="checkbox"
          data-testid={testId}
          checked={checked}
          disabled={disabled}
          onChange={(e) => onChange(e.target.checked)}
        />
        {title}
      </span>
      <span className={`${hint} pl-6`}>{text}</span>
    </label>
  );
}
