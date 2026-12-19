import type { ChoiceMessage } from '../frame/frameMessages';

// The answers a person has picked in the design and not confirmed yet. They have to outlive the Answers tab (switching to
// Comments unmounts it), so they live here, one store per review page, found by the page's `send` (stable for its lifetime).
export interface PendingChoice {
  q: string | null;
  value: string;
  label: string;
}

export interface PendingStore {
  subscribe: (listener: () => void) => () => void;
  get: () => readonly PendingChoice[];
  /** The newest choice for a question wins; a choice that names none is kept per value. */
  add: (choice: ChoiceMessage) => void;
  remove: (choice: PendingChoice) => void;
  /** Takes a frame choice once: a choice already taken (the same message) is ignored, and `accept` false drops it. */
  ingest: (choice: ChoiceMessage, accept: boolean) => void;
}

const keyOf = (choice: { q: string | null; value: string }) => choice.q ?? `~${choice.value}`;

function createStore(): PendingStore {
  let items: readonly PendingChoice[] = [];
  let ingested: ChoiceMessage | null = null;
  const listeners = new Set<() => void>();
  const set = (next: readonly PendingChoice[]) => {
    items = next;
    listeners.forEach((listener) => listener());
  };
  const add = (choice: ChoiceMessage) => {
    const next = { q: choice.q, value: choice.value, label: choice.label };
    set([...items.filter((item) => keyOf(item) !== keyOf(next)), next]);
  };
  return {
    subscribe: (listener) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    get: () => items,
    add,
    remove: (choice) => set(items.filter((item) => keyOf(item) !== keyOf(choice))),
    ingest: (choice, accept) => {
      if (ingested === choice) return;
      ingested = choice;
      if (accept) add(choice);
    },
  };
}

const stores = new WeakMap<object, PendingStore>();

export function pendingStoreFor(owner: object): PendingStore {
  let store = stores.get(owner);
  if (store === undefined) {
    store = createStore();
    stores.set(owner, store);
  }
  return store;
}
