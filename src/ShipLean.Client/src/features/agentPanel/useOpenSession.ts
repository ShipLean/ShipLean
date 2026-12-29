import { useCallback, useEffect, useRef } from 'react';
import { useItemPeek } from '../itemPeek/useItemPeek';
import { revealAgentPanel } from './revealAgentPanel';

/** Opens the item and brings its Agent panel into view. */
export function useOpenSession(): (itemKey: string) => void {
  const peek = useItemPeek();
  // A toast outlives the render that raised it, so the latest opener is kept. Once the screen is gone, it is that
  // screen's last one: the item opens over its address.
  const open = useRef(peek.open);
  useEffect(() => {
    open.current = peek.open;
  }, [peek.open]);
  return useCallback((itemKey: string) => {
    open.current(itemKey);
    revealAgentPanel(itemKey);
  }, []);
}
