import type { FindingsAgentRowDto } from '@shiplean/core/api/findings';
import { findingsTestIds as ids } from '../testIds';

export function AgentRow({ row }: { row: FindingsAgentRowDto }) {
  return (
    <li
      data-testid={ids.agentRow}
      className="grid grid-cols-[104px_minmax(0,1fr)_112px] items-center gap-2.5 px-3 py-[5px] text-[length:var(--text-sm)] phone:grid-cols-[88px_minmax(0,1fr)_112px]"
    >
      <span className="[overflow-wrap:anywhere]">{row.name}</span>
      <i
        aria-hidden="true"
        className="block h-[9px] rounded-[3px] bg-label-purple"
        style={{ width: `${row.barPercent}%` }}
      />
      <span className="text-right whitespace-nowrap tabular-nums">{row.label}</span>
    </li>
  );
}
