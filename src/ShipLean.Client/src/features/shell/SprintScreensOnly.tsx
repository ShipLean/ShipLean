import { useState, useSyncExternalStore } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { routePath } from '../../routes';
import { hasDirtyForm, subscribeDirtyForms } from '../workItem/form/unsavedRegistry';
import { useShellProject } from './useShellProject';
import { useProjects } from './useShellQueries';
import { useSprintsSetting } from './useSprintsEnabled';

const hasUnsavedForm = () => hasDirtyForm('page') || hasDirtyForm('modal');

// The layout route over the sprint screens. A project without sprints goes to Task boards, keeping an item open in the
// modal. While the projects load, a screen remembered as on is drawn; otherwise nothing is, so such a project never shows
// a sprint screen first, and a remembered off never loses the address of a project whose sprints are back on. A screen
// already shown when sprints are turned off stays while a form on it has unsaved changes (redirecting would drop them),
// and goes once the forms are clean.
export function SprintScreensOnly() {
  const { key } = useShellProject();
  const setting = useSprintsSetting();
  const loading = useProjects().isPending;
  const { pathname, search } = useLocation();
  const unsaved = useSyncExternalStore(subscribeDirtyForms, hasUnsavedForm);
  // The address last drawn with sprints on.
  const [shownAt, setShownAt] = useState<string>();
  if (setting === true && shownAt !== pathname) setShownAt(pathname);

  // Loaded without the project (not a member, or the read failed): the screen says so itself.
  if (key === undefined || setting === undefined) return loading ? null : <Outlet />;
  if (setting || (unsaved && shownAt === pathname)) return <Outlet />;
  if (loading) return null;
  const item = new URLSearchParams(search).get('item') ?? undefined;
  return <Navigate replace to={routePath('taskBoards', { key }, { item })} />;
}
