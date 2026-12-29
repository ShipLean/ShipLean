import { useMatch } from 'react-router-dom';
import type { EstimateUnit } from '@shiplean/core/api/estimates';
import { useProjectByKey } from '../realtime/useProjectByKey';

/**
 * The unit of the project in the address, for the filter builder and the board settings, which are handed no project id.
 * Outside a project, and while it is still loading, it counts as points.
 */
export function useRouteEstimateUnit(): EstimateUnit {
  const key = useMatch('/p/:key/*')?.params.key;
  return useProjectByKey(key).data?.estimateUnit ?? 'points';
}

/** The estimate field of the other unit: never offered, and noted on a clause that already uses it. */
export const hiddenEstimateField = (unit: EstimateUnit) =>
  unit === 'tokens' ? 'points' : 'estimateTokens';
