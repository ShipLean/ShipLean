import type { RouteId } from '../../routes';

export interface TourStep {
  // A data-testid value from a testIds.ts; null is a centred step with nothing lit.
  target: string | null;
  title: string;
  body: string;
  side?: 'top' | 'right' | 'bottom' | 'left';
}

export interface TourDefinition {
  id: string;
  // Bump it when the screen changes and everyone should see the tour again.
  version: number;
  screen: RouteId;
  steps: readonly TourStep[];
}
