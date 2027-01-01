import type { FindingsNameRowDto } from '@shiplean/core/api/findings';
import { NameTableRow } from './NameTableRow';

const head = 'border-b border-edge px-3 py-[7px] font-semibold whitespace-nowrap';

export function NamesTable({ names }: { names: readonly FindingsNameRowDto[] }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full border-collapse text-[length:var(--text-sm)] tabular-nums">
        <thead className="text-left text-[length:var(--text-xs)] text-ink-muted">
          <tr>
            <th className={head}>Name</th>
            <th className={head}>From</th>
            <th className={`${head} text-right`}>People</th>
            <th className={`${head} text-right`}>Uses</th>
            <th className={`${head} text-right`}>28 days before</th>
            <th className={`${head} text-right`}>Change</th>
          </tr>
        </thead>
        <tbody>
          {names.map((row) => (
            <NameTableRow key={`${row.source}:${row.name}`} row={row} />
          ))}
        </tbody>
      </table>
    </div>
  );
}
