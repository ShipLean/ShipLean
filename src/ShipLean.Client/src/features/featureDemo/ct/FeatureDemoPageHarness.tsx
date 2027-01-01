import { Route, Routes } from 'react-router-dom';
import { ToastHost } from '../../../components/ToastHost';
import { FeatureDemoPage } from '../../../pages/FeatureDemoPage';
import { LiveDot, useConnectionState, useProjectRealtime } from '../../../realtime';

// The page at its route, joined to the project's hub as the shell joins it, so a pushed event reaches its hooks.
export function FeatureDemoPageHarness() {
  useProjectRealtime('SHIP');
  const connection = useConnectionState();
  return (
    <>
      <LiveDot state={connection} />
      <Routes>
        <Route path="/p/:key/items/:itemKey/demo" element={<FeatureDemoPage />} />
      </Routes>
      <ToastHost />
    </>
  );
}
