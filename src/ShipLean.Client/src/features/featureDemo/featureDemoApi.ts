// The Feature demo's hooks. Its reads live under the project's demos key, so a reconnect refreshes them with the rest.
// Own writes set or invalidate directly (a tab ignores its own events).
import { useEffect } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  createFeatureDemo,
  fetchFeatureDemo,
  retryFeatureDemoYouTube,
  type FeatureDemoDto,
} from '@shiplean/core/api/featureDemos';
import { registerInvalidation } from '../../realtime';
import { demosRootKey } from '../demos/demosApi';

const featureDemoKey = (projectId: string, itemKey: string) =>
  [...demosRootKey(projectId), 'feature', itemKey] as const;

/**
 * One Feature's demo. The Feature page passes the state its live item is in, so finishing or reopening the Feature
 * there reads again; the answer for the same Feature stays on screen meanwhile.
 */
export function useFeatureDemo(projectId: string, itemKey: string, stateId: string | null = null) {
  return useQuery({
    queryKey: [...featureDemoKey(projectId, itemKey), stateId],
    queryFn: () => fetchFeatureDemo(projectId, itemKey),
    placeholderData: (previous) => (previous?.featureKey === itemKey ? previous : undefined),
  });
}

// featureDemoChanged names the Feature by id, which the demo's read doesn't carry: any Feature's event reads again.
// The header's facts and the covered list come from work items, and while there is a run its agent session and
// attachments show too. An invalidate during the first read joins that read, so it is cancelled first.
export function useFeatureDemoRealtime(projectId: string, itemKey: string) {
  const queryClient = useQueryClient();
  useEffect(() => {
    const queryKey = featureDemoKey(projectId, itemKey);
    const refetch = () =>
      void queryClient
        .cancelQueries({ queryKey })
        .then(() => queryClient.invalidateQueries({ queryKey }));
    const whileRunning = () => {
      const reads = queryClient.getQueriesData<FeatureDemoDto>({ queryKey });
      if (reads.some(([, demo]) => demo?.run != null)) refetch();
    };
    const unregister = [
      registerInvalidation('featureDemoChanged', refetch),
      registerInvalidation('workItemUpdated', refetch),
      registerInvalidation('workItemMoved', refetch),
      registerInvalidation('agentSessionChanged', whileRunning),
      registerInvalidation('attachmentsChanged', whileRunning),
    ];
    return () => unregister.forEach((off) => off());
  }, [projectId, itemKey, queryClient]);
}

function useFeatureDemoWrite(
  projectId: string,
  itemKey: string,
  write: (projectId: string, itemKey: string) => Promise<FeatureDemoDto>,
) {
  const queryClient = useQueryClient();
  const queryKey = featureDemoKey(projectId, itemKey);
  return useMutation({
    mutationFn: () => write(projectId, itemKey),
    onSuccess: (demo) => queryClient.setQueriesData({ queryKey }, demo),
    // A refusal usually means the page was stale: read it again.
    onError: () => queryClient.invalidateQueries({ queryKey }),
  });
}

export const useCreateFeatureDemo = (projectId: string, itemKey: string) =>
  useFeatureDemoWrite(projectId, itemKey, createFeatureDemo);

export const useRetryFeatureDemoYouTube = (projectId: string, itemKey: string) =>
  useFeatureDemoWrite(projectId, itemKey, retryFeatureDemoYouTube);
