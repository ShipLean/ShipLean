import type { ReactNode } from 'react';
import { findingsTestIds as ids } from '../testIds';

export function InstallationButton({
  pressed,
  onPress,
  title,
  children,
}: {
  pressed: boolean;
  onPress: () => void;
  /** The whole text, for a label the button's width cuts off. */
  title?: string;
  children: ReactNode;
}) {
  return (
    <button
      type="button"
      data-testid={ids.installationButton}
      aria-pressed={pressed}
      title={title}
      className={`${pressed ? 'btn-signal border border-signal touch:min-h-(--touch-target)' : 'btn'} max-w-[320px] min-w-0 font-semibold`}
      onClick={onPress}
    >
      <span className="truncate">{children}</span>
    </button>
  );
}
