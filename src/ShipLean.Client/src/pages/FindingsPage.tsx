import { useSearchParams } from 'react-router-dom';
import { findingsTestIds } from '../features/findings/testIds';
import { FindingsView } from '../features/findings/FindingsView';
import { findingsViewProps } from './findingsViewProps';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// Findings (SHIP-3260): the title over the view. The page owns the address; the view owns the read and what it shows.
export function FindingsPage() {
  const [params, setParams] = useSearchParams();
  return (
    <ProjectScreen routeId={pageRouteIds.findings} testId={findingsTestIds.page}>
      {(project) => (
        <>
          <h1 className="page-title mb-3">Findings</h1>
          <FindingsView {...findingsViewProps(project, params, setParams)} />
        </>
      )}
    </ProjectScreen>
  );
}
