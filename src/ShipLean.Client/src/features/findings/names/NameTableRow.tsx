import type { FindingsNameRowDto } from '@shiplean/core/api/findings';
import { findingsTestIds as ids } from '../testIds';

const cell = 'px-3 py-[7px]';
const number = `${cell} text-right whitespace-nowrap`;

export function NameTableRow({ row }: { row: FindingsNameRowDto }) {
  return (
    <tr data-testid={ids.nameRow} className="border-b border-edge last:border-b-0">
      <th scope="row" className={`${cell} text-left font-normal [overflow-wrap:anywhere]`}>
        {row.name}
      </th>
      <td className={`${cell} whitespace-nowrap`}>{row.sourceLabel}</td>
      <td className={number}>{row.peopleLabel}</td>
      <td className={number}>{row.usesLabel}</td>
      <td className={number}>{row.usesBeforeLabel}</td>
      <td className={number}>{row.changeLabel}</td>
    </tr>
  );
}
