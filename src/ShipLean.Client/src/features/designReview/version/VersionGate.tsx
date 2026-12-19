import type { ReactNode } from 'react';

// V1 fills this: it shows the new-version banner above `children` and decides when the frame swaps (D18).
export function VersionGate({ children }: { children: ReactNode }) {
  return <>{children}</>;
}
