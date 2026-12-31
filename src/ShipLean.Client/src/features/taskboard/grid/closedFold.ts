import type { ReactNode } from 'react';

/** A board that folds its closed stories and bugs: the grid draws `line` where they start, and them only while `open`. */
export interface ClosedFold {
  open: boolean;
  line: ReactNode;
}
