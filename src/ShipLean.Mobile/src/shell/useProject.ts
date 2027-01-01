import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import { listProjects, projectsKey } from '@shiplean/core/api/projects';
import { useQuery } from '@tanstack/react-query';

export interface ProjectResult {
  project: ProjectSummaryDto | undefined;
  // The project plans in sprints. On until the list says off: a server from before the setting sends nothing.
  sprintsOn: boolean;
  isLoading: boolean;
  error: Error | null;
}

// One project from the projects list Projects already loaded (the projectsKey query), by key.
export function useProject(projectKey: string): ProjectResult {
  const projects = useQuery({ queryKey: projectsKey, queryFn: listProjects });
  const project = projects.data?.find((p) => p.key === projectKey);
  return {
    project,
    sprintsOn: project?.sprintsEnabled !== false,
    isLoading: projects.isLoading,
    error: projects.error,
  };
}
