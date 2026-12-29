import { AGENT_RUN_MODES } from '@shiplean/core/api/agentRuns';
import { AGENT_SESSION_STATES } from '@shiplean/core/api/agentSessions';
import { sessionStateChips } from '../../../../agentPanel/sessionStateChips';
import { settingsTestIds as ids } from '../../../testIds';
import { useAgentConnections } from '../agentsApi';
import { runKinds } from './runKinds';
import { RunsSearch } from './RunsSearch';
import type { useRunsAddress } from './runsQuery';

/** Search, connection, kind and state. A changed filter closes the open run, which may not be in the new list. */
export function RunsFilters({ address, change, filtered }: ReturnType<typeof useRunsAddress>) {
  const connections = useAgentConnections().data ?? [];
  const select = (
    name: 'connection' | 'kind' | 'state',
    label: string,
    testId: string,
    options: { value: string; text: string }[],
  ) => (
    <select
      data-testid={testId}
      aria-label={label}
      className="field w-[150px] touch:h-[var(--touch-target)] touch:w-full"
      value={address[name] ?? ''}
      onChange={(event) => change({ [name]: event.target.value, run: undefined })}
    >
      <option value="">{`${label}: any`}</option>
      {options.map(({ value, text }) => (
        <option key={value} value={value}>
          {text}
        </option>
      ))}
    </select>
  );
  return (
    <div className="flex flex-wrap items-center gap-2 border-b border-edge px-4 py-2">
      <RunsSearch
        value={address.words ?? ''}
        onWrite={(words) => change({ words, run: undefined })}
      />
      {select(
        'connection',
        'Connection',
        ids.agentRunsConnection,
        connections.map((c) => ({
          value: c.id,
          text: c.archivedAt === null ? c.name : `${c.name} (archived)`,
        })),
      )}
      {select(
        'kind',
        'Kind',
        ids.agentRunsKind,
        AGENT_RUN_MODES.map((mode) => ({ value: mode, text: runKinds[mode] })),
      )}
      {select(
        'state',
        'State',
        ids.agentRunsState,
        AGENT_SESSION_STATES.map((state) => ({
          value: state,
          text: sessionStateChips[state].label,
        })),
      )}
      {filtered ? (
        <button
          type="button"
          data-testid={ids.agentRunsClear}
          className="btn-ghost"
          onClick={() =>
            change({
              words: undefined,
              connection: undefined,
              kind: undefined,
              state: undefined,
              run: undefined,
            })
          }
        >
          Clear
        </button>
      ) : null}
    </div>
  );
}
