import { Route, Routes } from 'react-router-dom';
import { LiveDot, useConnectionState, useProjectRealtime } from '../../../realtime';
import type { FeatureDemoSectionProps } from '../FeatureDemoSectionProps';
import { FeatureDemoSection } from '../FeatureDemoSection';

// The section on a project's route, joined to the project's hub as the shell joins it, so it reads the project's
// settings and a pushed event reaches its hooks.
export function FeatureDemoSectionHarness(props: FeatureDemoSectionProps) {
  useProjectRealtime('SHIP');
  const connection = useConnectionState();
  return (
    <>
      <LiveDot state={connection} />
      <Routes>
        <Route path="/p/:key/items/:itemKey" element={<FeatureDemoSection {...props} />} />
      </Routes>
    </>
  );
}
