import type { ToursDto } from '@shiplean/core/api/me';
import type { RouteId } from '../../routes';
import type { TourDefinition } from './types';

// The screen's tours this user has yet to see, in registry order.
export function pendingTours(
  registry: readonly TourDefinition[],
  screen: RouteId,
  state: ToursDto,
): TourDefinition[] {
  if (!state.enabled) return [];
  return registry.filter(
    (tour) => tour.screen === screen && tour.version > (state.seen[tour.id] ?? 0),
  );
}
