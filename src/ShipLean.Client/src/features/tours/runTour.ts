import type { Driver, DriveStep } from 'driver.js';
import { toursTestIds } from './testIds';
import type { TourDefinition, TourStep } from './types';

// The only file that loads driver.js, and it does so on demand: the library stays out of the first bundle.
export async function loadDriver() {
  const [library] = await Promise.all([
    import('driver.js'),
    import('driver.js/dist/driver.css'),
    import('./tour.css'),
  ]);
  return library.driver;
}

const selector = (target: string) => `[data-testid="${target}"]`;

// A step with a target that isn't on screen is dropped; one without a target is centred.
const isShown = ({ target }: TourStep) =>
  target === null || (document.querySelector(selector(target))?.getClientRects().length ?? 0) > 0;

const driveStep = ({ target, title, body, side }: TourStep): DriveStep => ({
  element: target === null ? undefined : selector(target),
  popover: { title, description: body, side },
});

/**
 * Shows the tour's steps that have something to point at, or returns null when none has. `onClosed` runs when the user
 * ends it (Done, ×, Esc or the overlay), with focus back where it was. The returned function tears it down without
 * calling `onClosed`.
 */
export function runTour(
  driver: Awaited<ReturnType<typeof loadDriver>>,
  tour: TourDefinition,
  onClosed: () => void,
): (() => void) | null {
  const steps = tour.steps.filter(isShown).map(driveStep);
  if (steps.length === 0) return null;
  const focused = document.activeElement;
  // The press of Esc that closed the item modal is what let this tour start, and its keyup is still to come: driver.js
  // may only close on a press that began while the tour was up.
  let escapePressed = false;
  const listening = new AbortController();
  window.addEventListener(
    'keydown',
    ({ key, repeat }) => {
      if (key === 'Escape' && !repeat) escapePressed = true;
    },
    { capture: true, signal: listening.signal },
  );
  const destroy = () => {
    listening.abort();
    instance.destroy();
  };
  const instance: Driver = driver({
    steps,
    popoverClass: 'sl-tour',
    showProgress: true,
    allowClose: true,
    animate: !window.matchMedia('(prefers-reduced-motion: reduce)').matches,
    overlayColor: 'var(--scrim)',
    overlayOpacity: 1,
    nextBtnText: 'Next',
    prevBtnText: 'Back',
    doneBtnText: 'Done',
    onPopoverRender: (popover, { driver: current }) => {
      const index = current.getActiveIndex() ?? 0;
      popover.wrapper.dataset.testid = toursTestIds.tourPopover;
      popover.wrapper.dataset.tour = tour.id;
      popover.wrapper.dataset.step = String(index);
      popover.closeButton.dataset.testid = toursTestIds.tourClose;
      popover.previousButton.dataset.testid = toursTestIds.tourPrev;
      popover.nextButton.dataset.testid =
        index === steps.length - 1 ? toursTestIds.tourDone : toursTestIds.tourNext;
      // driver.js focuses the first button, the ×, once this hook returns; Enter should walk the tour on instead.
      queueMicrotask(() => popover.nextButton.focus());
    },
    // Every way the user ends a tour comes through here. onDestroyed doesn't: driver.js skips it when the tour is
    // closed before its first transition has finished. destroy() itself never calls this.
    onDestroyStarted: (_element, _step, { reason }) => {
      if (reason === 'escape' && !escapePressed) return;
      destroy();
      if (focused instanceof HTMLElement && focused.isConnected) focused.focus();
      onClosed();
    },
  });
  instance.drive();
  return destroy;
}
