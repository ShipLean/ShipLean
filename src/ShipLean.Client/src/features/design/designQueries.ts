import { useQuery } from '@tanstack/react-query';
import {
  createMockupFrame,
  fetchDesignMockups,
  fetchFeatureMockups,
} from '@shiplean/core/api/design';

export const designMockupsKey = (projectId: string) => ['design', projectId, 'mockups'] as const;
export const featureMockupsKey = (projectId: string, itemKey: string) =>
  ['design', projectId, 'mockups', itemKey] as const;
const mockupFrameKey = (projectId: string, itemKey: string) =>
  ['design', projectId, 'mockups', itemKey, 'frame'] as const;

// Every Feature of the project with marked files, with the counts per label.
export function useDesignMockups(projectId: string) {
  return useQuery({
    queryKey: designMockupsKey(projectId),
    queryFn: () => fetchDesignMockups(projectId),
  });
}

// One Feature's marked pages and pictures. `enabled` is false until the caller knows the key.
export function useFeatureMockups(projectId: string, itemKey: string, enabled = true) {
  return useQuery({
    queryKey: featureMockupsKey(projectId, itemKey),
    queryFn: () => fetchFeatureMockups(projectId, itemKey),
    enabled,
  });
}

// A fresh frame token per open: nothing is kept after the viewer closes (gcTime 0) and nothing refetches while it is open.
export function useMockupFrame(projectId: string, itemKey: string, enabled: boolean) {
  return useQuery({
    queryKey: mockupFrameKey(projectId, itemKey),
    queryFn: () => createMockupFrame(projectId, itemKey),
    enabled,
    gcTime: 0,
    staleTime: Infinity,
    refetchOnWindowFocus: false,
    retry: false,
  });
}
