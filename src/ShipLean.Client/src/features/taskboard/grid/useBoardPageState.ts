import { useQuery } from '@tanstack/react-query';
import { useCallback, useState } from 'react';
import type { UserRef } from '@shiplean/core/api/refs';
import type { TaskboardViewDto } from '@shiplean/core/api/views';
import { fetchMe, meKey } from '../../../queries/shared';
import type { SheetAction } from '../../../touch/ActionSheet';
import { collapseAllMap } from './boardRowIds';

/** What a board page keeps about the board it shows: who is signed in, the chosen faces, the add box and the rows opened or closed. */
export function useBoardPageState(view: Pick<TaskboardViewDto, 'rows' | 'peopleRows'>) {
  const meDto = useQuery({ queryKey: meKey, queryFn: fetchMe }).data;
  const me: UserRef | undefined = meDto && {
    id: meDto.id,
    name: meDto.name,
    initials: meDto.initials,
    avatarColour: meDto.avatarColour,
    photoUrl: meDto.photoUrl,
  };
  const [faces, setFaces] = useState<ReadonlySet<string>>(new Set());
  const [adding, setAdding] = useState(false);
  // Rows the user has opened or closed, by row id; every other row follows its default (a completed story starts collapsed).
  const [toggled, setToggled] = useState<ReadonlyMap<string, boolean>>(new Map());
  // Stable, so the cards' drag refs are not re-attached on every render.
  const onLanded = useCallback(
    (rowId: string) => setToggled((current) => new Map(current).set(rowId, false)),
    [],
  );
  const isCollapsed = (rowId: string, completed: boolean) => toggled.get(rowId) ?? completed;
  const collapseActions: SheetAction[] = [
    {
      id: 'collapse-all',
      label: 'Collapse all stories',
      onSelect: () => setToggled(collapseAllMap(view, true)),
    },
    {
      id: 'expand-all',
      label: 'Expand all stories',
      onSelect: () => setToggled(collapseAllMap(view, false)),
    },
  ];
  return {
    me,
    people: view.peopleRows.flatMap((row) => (row.person ? [row.person] : [])),
    faces,
    toggleFace: (id: string) =>
      setFaces((current) => {
        const next = new Set(current);
        if (!next.delete(id)) next.add(id);
        return next;
      }),
    clearFaces: () => setFaces(new Set()),
    adding,
    openAdd: () => setAdding(true),
    closeAdd: () => setAdding(false),
    isCollapsed,
    onToggle: (rowId: string, completed: boolean) =>
      setToggled((current) => new Map(current).set(rowId, !isCollapsed(rowId, completed))),
    onLanded,
    collapseActions,
  };
}
