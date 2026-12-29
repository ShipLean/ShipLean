export const tourHarnessIds = {
  location: 'tour-harness-location',
  targetA: 'tour-harness-a',
  targetB: 'tour-harness-b',
  ready: 'tour-harness-ready',
  replay: 'tour-harness-replay',
  replays: 'tour-harness-replays',
  decision: 'tour-harness-decision',
  closeItem: 'tour-harness-close-item',
  // Never rendered: the target of the tour whose every step is dropped.
  missing: 'tour-harness-missing',
} as const;
