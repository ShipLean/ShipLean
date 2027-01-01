import type { FindingsNameRowDto } from '@shiplean/core/api/findings';
import { findingsTestIds as ids } from '../testIds';

const second = 'text-[length:var(--text-sm)] text-ink-muted';

// A name on a phone: who used it under the name, the change under the uses.
export function NameListRow({ row }: { row: FindingsNameRowDto }) {
  return (
    <li
      data-testid={ids.nameRow}
      className="flex justify-between gap-3 border-b border-edge px-3 py-[9px] last:border-b-0"
    >
      <div className="grid min-w-0 gap-px">
        <b className="font-semibold [overflow-wrap:anywhere]">{row.name}</b>
        <span className={second}>
          {row.peopleLongLabel === null
            ? row.sourceLabel
            : `${row.sourceLabel} · ${row.peopleLongLabel}`}
        </span>
      </div>
      <div className="grid flex-none justify-items-end gap-px tabular-nums">
        <b className="font-semibold">{row.usesLabel}</b>
        <span className={second}>
          {row.changeLabel === 'New'
            ? row.changeLabel
            : `${row.changeLabel} from ${row.usesBeforeLabel}`}
        </span>
      </div>
    </li>
  );
}
