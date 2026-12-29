import type { EstimateUnit } from '@shiplean/core/api/estimates';

/** A table heading or column menu entry: the points column is "Estimate" in a token project. */
export function columnLabel(id: string, label: string, unit: EstimateUnit): string {
  return id === 'points' && unit === 'tokens' ? 'Estimate' : label;
}
