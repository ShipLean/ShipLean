import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { routePath } from '../../routes';
import { useShellProject } from './useShellProject';
import { useProjects } from './useShellQueries';

// The layout route over the sprint screens. A project without sprints goes to Task boards, keeping an item open in the
// modal. Nothing is drawn until the projects have loaded, so such a project never shows a sprint screen first.
export function SprintScreensOnly() {
  const { project } = useShellProject();
  const loading = useProjects().isPending;
  const { search } = useLocation();
  // Loaded without the project (not a member, or the read failed): the screen says so itself.
  if (project === undefined) return loading ? null : <Outlet />;
  if (project.sprintsEnabled !== false) return <Outlet />;
  const item = new URLSearchParams(search).get('item') ?? undefined;
  return <Navigate replace to={routePath('taskBoards', { key: project.key }, { item })} />;
}
