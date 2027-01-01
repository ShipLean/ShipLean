import type { FindingsNameRowDto } from '@shiplean/core/api/findings';
import { NameListRow } from './NameListRow';

export function NameList({ names }: { names: readonly FindingsNameRowDto[] }) {
  return (
    <ul className="m-0 list-none p-0">
      {names.map((row) => (
        <NameListRow key={`${row.source}:${row.name}`} row={row} />
      ))}
    </ul>
  );
}
