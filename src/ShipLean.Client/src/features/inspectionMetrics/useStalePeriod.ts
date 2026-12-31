import { useEffect } from 'react';
import { useShellProject } from '../shell/useShellProject';
import { useProjects } from '../shell/useShellQueries';

// A week's id is its day number in the first group and zeros after it; a sprint's id never is.
const WEEK_ID = /^[0-9a-f]{8}-0000-0000-0000-000000000000$/i;

/**
 * What to do about a period the server refused. An address kept across a change of the sprints setting names the other
 * kind of period, and a week can fall out of the project's list: once the loaded project list confirms the setting, `drop`
 * takes the id out of the address (`onDrop`, which replaces it). A sprint id in a project with sprints is left to the
 * page's error, which says the sprint is not there. `wait` is true while nothing should be said yet, and `missing`
 * is what that error calls the id: without the project list there is no saying it was a sprint's.
 */
export function useStalePeriod(
  refused: string | null,
  onDrop: () => void,
): { wait: boolean; missing: 'sprint' | 'period' } {
  const { project } = useShellProject();
  const loading = useProjects().isPending;
  const drop =
    refused !== null &&
    project !== undefined &&
    (project.sprintsEnabled === false || WEEK_ID.test(refused));
  useEffect(() => {
    if (drop) onDrop();
  }, [drop, onDrop]);
  return {
    wait: drop || (refused !== null && loading),
    missing: project === undefined ? 'period' : 'sprint',
  };
}
