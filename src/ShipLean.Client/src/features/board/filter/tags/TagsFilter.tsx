import type { ReactNode } from 'react';
import type { BoardViewDto } from '@shiplean/core/api/views';
import type { Level } from '../../../../routes';
import type { BoardFilterQuery } from '../../boardApi';
import { boardTestIds as ids } from '../../testIds';
import { TagsMenu } from './TagsMenu';
import { TagsPanel } from './TagsPanel';

export interface TagsFilterProps {
  projectId: string;
  level: Level;
  board: Pick<BoardViewDto, 'tags' | 'untaggedCount' | 'columns'>;
  filter: BoardFilterQuery;
  onChange: (filter: BoardFilterQuery) => void;
  /** In the phone's Filter sheet, where it draws its own Tags label. */
  inSheet: boolean;
}

// The Tags filter: a button with a panel under it in the filter bar, the same panel standing open under a Tags label
// in the phone's Filter sheet.
export function TagsFilter({ inSheet, ...props }: TagsFilterProps): ReactNode {
  if (!inSheet) return <TagsMenu {...props} />;
  return (
    <div className="grid gap-1">
      <span
        data-testid={ids.tagsLabel}
        className="text-[length:var(--text-xs)] font-medium text-ink-muted"
      >
        Tags
      </span>
      <div className="rounded-panel border border-edge bg-panel p-2">
        <TagsPanel {...props} focusAfterClear={false} />
      </div>
    </div>
  );
}
