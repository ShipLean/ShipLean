import { useEffect } from 'react';
import { readRememberedSprints, rememberSprints } from './rememberedSprints';
import { useShellProject } from './useShellProject';
import { useProjects } from './useShellQueries';

// The current project's sprints setting: from the project list, and while that loads, what this browser saw last.
// Undefined when neither says (nothing remembered, or the caller is not a member).
export function useSprintsSetting(): boolean | undefined {
  const { key, project } = useShellProject();
  const loaded = useProjects().data !== undefined;
  const listed = project === undefined ? undefined : project.sprintsEnabled !== false;
  useEffect(() => {
    if (key !== undefined && listed !== undefined) rememberSprints(key, listed);
  }, [key, listed]);
  if (loaded || key === undefined) return listed;
  return readRememberedSprints(key);
}

// Whether the current project plans in sprints. On while nothing says otherwise, so a project with sprints on
// (the default) never loses a sprint control for a moment.
export function useSprintsEnabled(): boolean {
  return useSprintsSetting() !== false;
}
