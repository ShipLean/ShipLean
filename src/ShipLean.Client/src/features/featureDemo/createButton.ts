import type { FeatureDemoDto } from '@shiplean/core/api/featureDemos';

/**
 * What Create demo looks like: pressable, off with the server's reason, or not drawn (while an agent is working, and
 * when the server refuses without saying why).
 */
export function createButton({ status, actions }: FeatureDemoDto) {
  if (status === 'working') return { canPress: false, reason: null };
  return {
    canPress: actions.canCreate,
    reason: actions.canCreate ? null : actions.createBlockedMessage,
  };
}
