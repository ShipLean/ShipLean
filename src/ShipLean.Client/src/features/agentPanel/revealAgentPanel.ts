// A screen asks for an item's Agent panel to be shown before that panel is drawn: the item's page fills in as its reads
// answer. The request waits here until the panel of that item takes it.
const LIMIT_MS = 10_000;
// A person who does something first keeps their place.
const INPUT = ['pointerdown', 'wheel', 'keydown', 'touchstart'] as const;

interface Request {
  itemKey: string;
  timer: ReturnType<typeof setTimeout>;
}

let request: Request | null = null;
const listeners = new Set<() => void>();

const publish = () => listeners.forEach((listener) => listener());

/** Forgets the waiting request. */
export function clearReveal() {
  if (!request) return;
  clearTimeout(request.timer);
  request = null;
  for (const type of INPUT) window.removeEventListener(type, clearReveal, true);
  publish();
}

/** Asks for that item's panel to be brought into view. One request waits at a time. Returns its cancel. */
export function revealAgentPanel(itemKey: string): () => void {
  clearReveal();
  const mine: Request = { itemKey, timer: setTimeout(clearReveal, LIMIT_MS) };
  request = mine;
  for (const type of INPUT) window.addEventListener(type, clearReveal, true);
  publish();
  return () => {
    if (request === mine) clearReveal();
  };
}

export const pendingReveal = (): string | null => request?.itemKey ?? null;

export function subscribeReveal(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}
