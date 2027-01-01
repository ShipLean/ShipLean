// How many of the project's customised prompts have a ShipLean update, for the count on Ways of working in the menu.
import { skipToken, useQuery } from '@tanstack/react-query';
import { getPromptMark } from '@shiplean/core/api/prompts';
import { promptsRootKey } from './usePrompts';

/** Read only while `enabled` (the caller is a project admin). Under the prompts root, so every write reads it again. */
export function usePromptMark(projectId: string, enabled: boolean) {
  return useQuery({
    queryKey: [...promptsRootKey(projectId), 'mark'],
    queryFn: enabled ? () => getPromptMark(projectId) : skipToken,
    // A write on the page waits for the reads it invalidates, so a failing count must not sit through retries.
    retry: false,
  });
}
