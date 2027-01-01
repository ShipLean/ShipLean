import { Route, Routes } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { ListMode } from '../list/ListMode';

// CT-only: the Stories List under a route that names the project, so the shell knows which one it is.
export function ListOnProjectRouteHarness({ project }: { project: ProjectDto }) {
  return (
    <Routes>
      <Route path="/p/:key/*" element={<ListMode project={project} />} />
    </Routes>
  );
}
