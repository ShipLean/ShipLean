import { useLocation } from 'react-router-dom';
import { AppRoutes } from '../../../AppRoutes';
import { findingsHarnessIds } from './harnessIds';

// The app, with the router's address written out: component tests run on a memory router.
export function FindingsHarness() {
  const location = useLocation();
  return (
    <>
      <AppRoutes />
      <output data-testid={findingsHarnessIds.location} className="sr-only">
        {`${location.pathname}${location.search}`}
      </output>
    </>
  );
}
