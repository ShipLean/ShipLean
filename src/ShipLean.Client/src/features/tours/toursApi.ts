import { api } from '@shiplean/core/api/client';
import type { TourDefinition } from './types';

// The seen versions are the `tours` preference; the whole map is written each time.
export const saveToursSeen = (seen: Record<string, number>) =>
  api.put<void>('/api/me/preferences/tours', seen);

export const withSeen = (
  seen: Record<string, number>,
  tour: TourDefinition,
): Record<string, number> => ({ ...seen, [tour.id]: tour.version });
