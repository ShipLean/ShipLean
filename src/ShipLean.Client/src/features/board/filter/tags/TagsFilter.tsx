import type { ReactNode } from 'react';
import type { BoardViewDto } from '@shiplean/core/api/views';
import type { Level } from '../../../../routes';
import type { BoardFilterQuery } from '../../boardApi';

export interface TagsFilterProps {
  projectId: string;
  level: Level;
  board: Pick<BoardViewDto, 'tags' | 'untaggedCount' | 'columns'>;
  filter: BoardFilterQuery;
  onChange: (filter: BoardFilterQuery) => void;
  /** In the phone's Filter sheet, where it draws its own Tags label. */
  inSheet: boolean;
}

// The Tags menu of the filter bar.
// TODO: draws the menu (button, panel, Any/All switch, No tags); it draws nothing until then.
export function TagsFilter(props: TagsFilterProps): ReactNode {
  void props;
  return null;
}
