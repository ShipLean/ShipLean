import { Route, Routes, useLocation } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { BacklogSlots } from '../../../pages/BacklogSlots';

function Address() {
  const { pathname, search } = useLocation();
  return <output data-testid="harness-address">{pathname + search}</output>;
}

// CT-only: the Stories backlog page's slots on their route, with the address they are open at.
export function BacklogPageHarness({ project }: { project: ProjectDto }) {
  return (
    <>
      <Address />
      <Routes>
        <Route
          path="/p/:key/backlogs/stories"
          element={<BacklogSlots project={project} level="stories" />}
        />
      </Routes>
    </>
  );
}
