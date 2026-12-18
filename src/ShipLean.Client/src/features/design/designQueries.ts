import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  addDesignCheckStory,
  createMockupFrame,
  fetchDesignMockups,
  fetchDesignSystem,
  fetchFeatureMockups,
  readDesignSystem,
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

export const designSystemKey = (projectId: string) => ['design', projectId, 'system'] as const;

// What the project's repository says about its design system (C5). Both Design pages read this one answer.
export function useDesignSystem(projectId: string) {
  return useQuery({
    queryKey: designSystemKey(projectId),
    queryFn: () => fetchDesignSystem(projectId),
  });
}

// Reads the repository now; the answer replaces the query's data.
export function useReadDesignSystem(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: () => readDesignSystem(projectId),
    onSuccess: (answer) => client.setQueryData(designSystemKey(projectId), answer),
  });
}

// Adds a story for a failing check (or returns its open one); the checks then show its key.
export function useAddDesignCheckStory(projectId: string) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (checkId: string) => addDesignCheckStory(projectId, checkId),
    onSuccess: () => client.invalidateQueries({ queryKey: designSystemKey(projectId) }),
  });
}
