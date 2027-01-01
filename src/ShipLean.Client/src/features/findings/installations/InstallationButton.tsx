import type { ReactNode } from 'react';
import { findingsTestIds as ids } from '../testIds';

export function InstallationButton({
  pressed,
  onPress,
  children,
}: {
  pressed: boolean;
  onPress: () => void;
  children: ReactNode;
}) {
  return (
    <button
      type="button"
      data-testid={ids.installationButton}
      aria-pressed={pressed}
      className={`${pressed ? 'btn-signal border border-signal touch:min-h-(--touch-target)' : 'btn'} font-semibold`}
      onClick={onPress}
    >
      {children}
    </button>
  );
}
