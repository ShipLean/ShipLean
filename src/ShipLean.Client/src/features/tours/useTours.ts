import { useQueryClient, type QueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useRef, useState } from 'react';
import type { MeDto } from '@shiplean/core/api/me';
import { showToast } from '../../components/toastStore';
import { useRouteQuery } from '../../pages/useRouteQuery';
import { meKey } from '../../queries/shared';
import type { RouteId } from '../../routes';
import { useMe } from '../shell/useShellQueries';
import { pendingTours } from './pendingTours';
import { useScreenTours } from './registry';
import { loadDriver, runTour } from './runTour';
import { saveToursSeen, withSeen } from './toursApi';
import { isTourRunning, reportTourDecision, setTourRunning, subscribeReplay } from './tourStore';
import type { TourDefinition } from './types';

// Each save writes the whole map, so one waits for the one before it: two tours closed in quick succession both stay.
let saving = Promise.resolve();

function saveSeen(queryClient: QueryClient, tour: TourDefinition) {
  // Nothing may escape: a rejected chain would save no later tour.
  saving = saving.then(async () => {
    try {
      const current = queryClient.getQueryData<MeDto>(meKey);
      if (!current) return;
      const seen = withSeen(current.tours.seen, tour);
      await saveToursSeen(seen);
      queryClient.setQueryData<MeDto>(meKey, (me) => me && { ...me, tours: { ...me.tours, seen } });
      void queryClient.invalidateQueries({ queryKey: meKey });
    } catch {
      showToast("Could not save that you've seen this tour.", { tone: 'danger' });
    }
  });
}

/** A page calls this once its data has loaded (`ready`), so the tour's targets exist. */
export function useTours(screen: RouteId, ready: boolean): void {
  const queryClient = useQueryClient();
  const tours = useScreenTours(screen);
  const meLoaded = useMe().data !== undefined;
  const item = useRouteQuery().item;
  const mayStart = ready && meLoaded && item === undefined;

  // The screen this mount has made its one automatic decision for.
  const decided = useRef<RouteId | null>(null);
  // The tours a replay request still has to show.
  const replay = useRef<readonly TourDefinition[]>([]);
  // Tears down the tour on screen.
  const stop = useRef<(() => void) | null>(null);
  // Bumped to look again: a replay was asked for, or a tour closed.
  const [turn, setTurn] = useState(0);

  // Takes the tour off the screen: nothing is saved, and replays queued behind it are dropped.
  const abandon = useCallback(() => {
    if (!stop.current) return;
    stop.current();
    stop.current = null;
    replay.current = [];
    setTourRunning(false);
  }, []);

  // Leaving the screen ends its tour.
  useEffect(
    () => () => {
      abandon();
      replay.current = [];
    },
    [screen, abandon],
  );

  // So does an item modal opening over it, or the screen ceasing to be ready.
  useEffect(() => {
    if (!mayStart) abandon();
  }, [mayStart, abandon]);

  useEffect(
    () =>
      subscribeReplay((requested) => {
        if (requested !== screen) return;
        replay.current = tours;
        setTurn((value) => value + 1);
      }),
    [screen, tours],
  );

  useEffect(() => {
    if (!mayStart || isTourRunning()) return;
    const replaying = replay.current.length > 0;
    if (!replaying && decided.current === screen) return;

    const decide = (tourId: string | null) => {
      if (decided.current === screen) return;
      decided.current = screen;
      reportTourDecision(screen, tourId);
    };
    const candidates = replaying
      ? replay.current
      : pendingTours(tours, screen, queryClient.getQueryData<MeDto>(meKey)!.tours).slice(0, 1);
    if (candidates.length === 0) {
      decide(null);
      return;
    }

    // Claimed before driver.js has loaded; given back if this attempt is dropped or shows nothing.
    setTourRunning(true);
    let claimed = true;
    let dropped = false;
    const release = () => {
      if (claimed) setTourRunning(false);
      claimed = false;
    };
    loadDriver().then(
      (driver) => {
        if (dropped) return;
        for (const [index, tour] of candidates.entries()) {
          stop.current = runTour(driver, tour, () => {
            stop.current = null;
            setTourRunning(false);
            saveSeen(queryClient, tour);
            setTurn((value) => value + 1);
          });
          if (!stop.current) continue;
          // The tour owns the claim from here.
          claimed = false;
          if (replaying) replay.current = candidates.slice(index + 1);
          decide(tour.id);
          return;
        }
        replay.current = [];
        release();
        decide(null);
      },
      () => {
        if (dropped) return;
        // The user asked for a replay, so says so; an automatic tour fails silently.
        if (replaying)
          showToast('Could not start the tour. Reload the page and try again.', { tone: 'danger' });
        replay.current = [];
        release();
        decide(null);
      },
    );
    return () => {
      dropped = true;
      release();
    };
  }, [mayStart, turn, screen, tours, queryClient]);
}
