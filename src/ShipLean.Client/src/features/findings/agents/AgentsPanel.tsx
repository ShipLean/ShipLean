import type { FindingsAgentsDto } from '@shiplean/core/api/findings';
import { findingsTestIds as ids } from '../testIds';
import { AgentRow } from './AgentRow';

// Which agents made the tool calls, as bars against the largest.
export function AgentsPanel({ agents }: { agents: FindingsAgentsDto }) {
  return (
    <section data-testid={ids.agents} className="rounded-panel border border-edge bg-panel">
      <h2 className="m-0 border-b border-edge px-3 py-[9px] text-[length:var(--text-md)] font-semibold">
        Agents{' '}
        <span className="ml-1.5 text-[length:var(--text-sm)] font-normal text-ink-muted">
          {agents.totalLabel}
        </span>
      </h2>
      <ul className="m-0 list-none px-0 py-1.5">
        {agents.rows.map((row) => (
          <AgentRow key={row.name} row={row} />
        ))}
      </ul>
    </section>
  );
}
