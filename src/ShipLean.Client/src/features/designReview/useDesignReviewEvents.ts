import { useEffect } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { registerInvalidation } from '../../realtime';
import { designReviewKey } from './designReviewQueries';

// A teammate, the agent or a new upload changed this design's review state: read it again. The page's own writes invalidate
// directly, and the event of this tab's own write never arrives here.
export function useDesignReviewEvents(
  projectId: string,
  itemKey: string,
  name: string,
  workItemId: string | undefined,
) {
  const queryClient = useQueryClient();
  useEffect(() => {
    if (workItemId === undefined) return undefined;
    return registerInvalidation('designReviewChanged', (event) => {
      if (event.workItemId === workItemId && event.designName === name) {
        void queryClient.invalidateQueries({ queryKey: designReviewKey(projectId, itemKey, name) });
      }
    });
  }, [projectId, itemKey, name, workItemId, queryClient]);
}
