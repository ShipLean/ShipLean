import { Route, Routes, useSearchParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { Shell } from '../../../../Shell';
import { ritualFixtures } from '../../fixtures';
import { RitualRuns } from '../RitualRuns';

const project: ProjectDto = {
  id: 'p1',
  key: 'SHIP',
  name: 'Storefront',
  description: '',
  role: 'admin',
  memberCount: 5,
  workingDays: [1, 2, 3, 4, 5],
  velocityWindow: 3,
  velocityOverride: null,
  nextItemNumber: 184,
};

// The card "Runs" inside the shell, so the side menu and the table share one query client. The open run is kept in the address
// (`run`), as the ritual page keeps it.
function RunsPage() {
  const [params, setParams] = useSearchParams();
  return (
    <RitualRuns
      project={project}
      ritual={ritualFixtures.ritual}
      runId={params.get('run') ?? undefined}
      onRunChange={(runId) => setParams(runId === undefined ? {} : { run: runId })}
    />
  );
}

export function RitualRunsShellHarness() {
  return (
    <Routes>
      <Route element={<Shell />}>
        <Route path="/p/:key/rituals/:ritualId" element={<RunsPage />} />
      </Route>
    </Routes>
  );
}
