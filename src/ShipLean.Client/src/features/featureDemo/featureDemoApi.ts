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
import { refetchOnEvents } from '../../queries/refetchOnEvents';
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

// The covered list and the header's facts come from work items. The section shows none of them, and reads again when
// its Feature changes state through the state id in its key.
const PAGE_EVENTS = [
  'featureDemoChanged',
  'workItemCreated',
  'workItemUpdated',
  'workItemMoved',
  'workItemRemoved',
  'agentSessionChanged',
  'attachmentsChanged',
] as const;
const SECTION_EVENTS = ['featureDemoChanged', 'agentSessionChanged', 'attachmentsChanged'] as const;

/**
 * Reads the demo again on the project's events. The Demo section passes its Feature's id; the page has none to pass,
 * as the demo's read doesn't carry it, so any Feature's featureDemoChanged reads the page again.
 */
export function useFeatureDemoRealtime(projectId: string, itemKey: string, sectionItemId?: string) {
  const queryClient = useQueryClient();
  useEffect(() => {
    const queryKey = featureDemoKey(projectId, itemKey);
    // A run's agent session and upload show only while it is under way; `run` stays set long after that.
    const underWay = () =>
      queryClient
        .getQueriesData<FeatureDemoDto>({ queryKey })
        .some(([, demo]) => demo?.status === 'requested' || demo?.status === 'working');
    return refetchOnEvents(
      queryClient,
      sectionItemId === undefined ? PAGE_EVENTS : SECTION_EVENTS,
      queryKey,
      (event) => {
        if (event.type === 'agentSessionChanged' || event.type === 'attachmentsChanged') {
          return underWay();
        }
        if (event.type === 'featureDemoChanged' && sectionItemId !== undefined) {
          return event.featureId === sectionItemId;
        }
        return true;
      },
    );
  }, [projectId, itemKey, sectionItemId, queryClient]);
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
