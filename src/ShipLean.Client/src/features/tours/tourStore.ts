import type { RouteId } from '../../routes';

// What the replay entry, the runner and tests tell each other; nothing here is rendered state.
type ReplayListener = (screen: RouteId) => void;
type DecisionListener = (screen: RouteId, tourId: string | null) => void;

const replayListeners = new Set<ReplayListener>();
const decisionListeners = new Set<DecisionListener>();
let running = false;

export function requestReplay(screen: RouteId) {
  replayListeners.forEach((listener) => listener(screen));
}

export function subscribeReplay(listener: ReplayListener): () => void {
  replayListeners.add(listener);
  return () => {
    replayListeners.delete(listener);
  };
}

export function isTourRunning(): boolean {
  return running;
}

export function setTourRunning(value: boolean) {
  running = value;
}

/** The runner's one decision per mount: the id of the tour it starts, or null when it starts none. */
export function reportTourDecision(screen: RouteId, tourId: string | null) {
  decisionListeners.forEach((listener) => listener(screen, tourId));
}

export function subscribeDecision(listener: DecisionListener): () => void {
  decisionListeners.add(listener);
  return () => {
    decisionListeners.delete(listener);
  };
}
