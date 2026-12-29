import { useEffect } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { registerInvalidation } from '../../../realtime';
import { workItemKey } from '../workItemApi';

// What a `workItemUpdated` calls the fields that change a token sum or what is left.
const SUMMED_FIELDS = ['state', 'estimateTokens'];

// Adding a child doesn't bump the parent's revision, so the parent's `children` go stale on their own: refetch the parent
// when a task is created under it, removed from it or moved onto it (an event carrying its id as `parentId`), when one of
// its children changes (a state move, a rename), and when any item's parent is edited (that event names no parent, so the
// gaining or losing item can't be told apart). In a token project a row also shows the sum under its child, so a create,
// remove or move under a child refetches too, and so does any state move or new estimate (neither event says where the
// item sits). Those extra reads are of the item alone, not of the comments, history and links keyed under it.
export function useChildEvents(projectId: string, itemKey: string, item: WorkItemDto | undefined) {
  const queryClient = useQueryClient();
  const id = item?.id;
  const childIds = (item?.children ?? []).map((child) => child.id).join(',');
  const summed = item?.tokens != null;
  useEffect(() => {
    if (id === undefined) return undefined;
    const children = new Set(childIds === '' ? [] : childIds.split(','));
    const key = workItemKey(projectId, itemKey);
    const refetch = () => {
      void queryClient.invalidateQueries({ queryKey: key });
    };
    const refetchItem = () => {
      void queryClient.invalidateQueries({ queryKey: key, exact: true });
    };
    const underChild = (parentId: string | null) =>
      summed && parentId !== null && children.has(parentId);
    const ofParent = (event: { parentId: string | null }) => {
      if (event.parentId === id) refetch();
      else if (underChild(event.parentId)) refetchItem();
    };
    const ofMove = (event: { id: string; parentId: string | null }) => {
      if (children.has(event.id) || event.parentId === id) refetch();
      else if (underChild(event.parentId)) refetchItem();
    };
    const ofUpdate = (event: { id: string; fields: string[] }) => {
      if (children.has(event.id) || event.fields.includes('parent')) refetch();
      else if (summed && event.fields.some((field) => SUMMED_FIELDS.includes(field))) refetchItem();
    };
    const unregister = [
      registerInvalidation('workItemCreated', ofParent),
      registerInvalidation('workItemRemoved', ofParent),
      registerInvalidation('workItemUpdated', ofUpdate),
      registerInvalidation('workItemMoved', ofMove),
    ];
    return () => unregister.forEach((off) => off());
  }, [id, childIds, summed, projectId, itemKey, queryClient]);
}
