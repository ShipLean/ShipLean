// Token estimates (SHIP-177 contracts C1 to C3 and C7). C# twin: ShipLean.Contracts.
import { api } from './client';

export type EstimateUnit = 'points' | 'tokens';

/**
 * The estimate of an item. What shows is own, else childSum, else "not estimated". left is what is still open of it,
 * unestimated how many items under it have no estimate, and sumOver that childSum is more than 25 % over own.
 */
export interface TokenEstimateDto {
  own: number | null;
  childSum: number | null;
  left: number;
  unestimated: number;
  sumOver: boolean;
}

/** The sum of a group of items. */
export interface TokenTotalDto {
  total: number;
  left: number;
  unestimated: number;
}

/** What switching the project to tokens would turn into estimates and hide. */
export interface EstimateSwitchDto {
  /** Items with a well-formed `ctx:<n>k` tag. */
  taggedTasks: number;
  /** Items with story points. */
  pointedItems: number;
}

// GET /api/projects/{id}/estimate-switch: project admins only.
export const getEstimateSwitch = (projectId: string) =>
  api.get<EstimateSwitchDto>(`/api/projects/${projectId}/estimate-switch`);
