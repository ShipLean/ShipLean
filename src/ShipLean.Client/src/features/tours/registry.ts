import { createContext, useContext, useMemo } from 'react';
import type { RouteId } from '../../routes';
import type { TourDefinition } from './types';

// Every guided tour of the app. registry.test.ts checks each entry.
export const tours: readonly TourDefinition[] = [];

// Production never renders a provider; a test harness wraps itself in one to bring its own tours.
export const TourRegistryContext = createContext<readonly TourDefinition[]>(tours);

// The screen's tours, in registry order.
export function useScreenTours(screen: RouteId): readonly TourDefinition[] {
  const registry = useContext(TourRegistryContext);
  return useMemo(() => registry.filter((tour) => tour.screen === screen), [registry, screen]);
}
