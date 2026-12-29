import { useCallback } from 'react';
import { showToast } from '../../components/toastStore';
import { useOpenSession } from './useOpenSession';

/** A toast that says why a locked item stayed, with a way to the agent's session. */
export function useLockedToast(): (itemKey: string, message: string) => void {
  const openSession = useOpenSession();
  return useCallback(
    (itemKey: string, message: string) => {
      showToast(message, {
        tone: 'warn',
        action: { label: 'Open the session', onClick: () => openSession(itemKey) },
      });
    },
    [openSession],
  );
}
