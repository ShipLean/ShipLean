import type { FindingsNameRowDto } from '@shiplean/core/api/findings';
import { useTouchShell } from '../../../touch/useTouchShell';
import { findingsTestIds as ids } from '../testIds';
import { NameList } from './NameList';
import { NamesTable } from './NamesTable';

// What was used: a table, or two-line rows on a phone.
export function NamesPanel({
  names,
  note,
}: {
  names: readonly FindingsNameRowDto[];
  note: string | null;
}) {
  const phone = useTouchShell().viewport === 'phone';
  const Rows = phone ? NameList : NamesTable;
  return (
    <section data-testid={ids.names} className="rounded-panel border border-edge bg-panel">
      <h2 className="m-0 border-b border-edge px-3 py-[9px] text-[length:var(--text-md)] font-semibold">
        What people and agents used
      </h2>
      {names.length === 0 ? (
        <p data-testid={ids.noUses} className="m-0 p-3 text-ink-muted">
          No uses in the last 56 days.
        </p>
      ) : (
        <Rows names={names} />
      )}
      {note === null ? null : (
        <p
          data-testid={ids.namesNote}
          className="m-0 border-t border-edge px-3 py-2 text-[length:var(--text-sm)] text-ink-muted"
        >
          {note}
        </p>
      )}
    </section>
  );
}
