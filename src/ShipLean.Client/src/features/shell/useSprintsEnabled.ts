import { useShellProject } from './useShellProject';

// Whether the current project plans in sprints. On while the project is still loading, so a project with sprints on
// (the default) never loses a sprint control for a moment.
export function useSprintsEnabled(): boolean {
  return useShellProject().project?.sprintsEnabled !== false;
}
