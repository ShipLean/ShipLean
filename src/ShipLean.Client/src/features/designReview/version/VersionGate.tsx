import type { ReactNode } from 'react';

// TODO: placeholder until the version gate (the new-version banner and the swap that keeps your place) replaces it. It is
// mounted once around the whole page, so it works on desktop and on a phone with no sheet open; the banner renders into the
// slot under the panel's header (design-review-version-banner-slot) or at the top of a sheet.
export function VersionGate({ children }: { children: ReactNode }) {
  return <>{children}</>;
}
