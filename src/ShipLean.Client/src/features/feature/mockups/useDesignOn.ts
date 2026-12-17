import { useProjects } from '../../shell/useShellQueries';

/**
 * Whether the project has Design turned on. Read from the projects list rather than the shell project: the Feature page
 * is mounted where the shell has no project. Unknown (still loading) counts as off.
 */
export function useDesignOn(projectId: string): boolean {
  return useProjects().data?.find((summary) => summary.id === projectId)?.designEnabled === true;
}
