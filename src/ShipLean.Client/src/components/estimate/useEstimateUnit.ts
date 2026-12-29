import type { EstimateUnit } from '@shiplean/core/api/estimates';
import { useProjects } from '../../features/shell/useShellQueries';

/**
 * The unit the project estimates in, for menus, headers and forms with no row at hand: anything with a row draws from its
 * tokens. Read from the projects list, like useDesignOn. Unknown (still loading) counts as points.
 */
export function useEstimateUnit(projectId: string): EstimateUnit {
  const summary = useProjects().data?.find((project) => project.id === projectId);
  return summary?.estimateUnit ?? 'points';
}
