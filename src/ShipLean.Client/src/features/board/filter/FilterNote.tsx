import type { BoardColumnDto } from '@shiplean/core/api/views';
import type { BoardFilterQuery } from '../boardApi';
import { boardTestIds as ids } from '../testIds';
import { filterCount, hiddenCards } from './filterQuery';

// Said next to the summary while a filter is on: hidden cards still count toward every column's WIP.
export function FilterNote({
  columns,
  filter,
}: {
  columns: BoardColumnDto[];
  filter: BoardFilterQuery;
}) {
  if (filterCount(filter) === 0) return null;
  const hidden = hiddenCards(columns);
  const lead = `${hidden} ${hidden === 1 ? 'card' : 'cards'} hidden by the filter`;
  const tail = ' · WIP counts include hidden cards';
  // The second part shows from 1440 px wide, where it fits the toolbar; the title and a screen-reader copy carry the
  // whole sentence at every width.
  return (
    <span
      data-testid={ids.filterNote}
      data-hidden={hidden}
      title={`${lead}${tail}`}
      className="text-ink-muted"
    >
      <span aria-hidden="true">
        {lead}
        <span className="hidden min-[1440px]:inline">{tail}</span>
      </span>
      <span className="sr-only">{`${lead}${tail}`}</span>
    </span>
  );
}
