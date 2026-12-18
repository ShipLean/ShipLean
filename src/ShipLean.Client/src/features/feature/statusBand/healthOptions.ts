import type { FeatureHealth } from '@shiplean/core/api/screens';

// The colour of each health: the dot, and on a desktop the label too.
export const healthTone: Record<FeatureHealth, string> = {
  onTrack: 'var(--color-ok)',
  atRisk: 'var(--color-warn)',
  blocked: 'var(--color-danger)',
};

export const healthOptions: readonly { value: FeatureHealth; label: string; hint: string }[] = [
  { value: 'onTrack', label: 'On track', hint: 'going to plan' },
  { value: 'atRisk', label: 'At risk', hint: 'may miss the goal or date' },
  { value: 'blocked', label: 'Blocked', hint: "can't move until something changes" },
];

export const healthLabel = (health: FeatureHealth | null): string =>
  healthOptions.find((option) => option.value === health)?.label ?? 'Set health';
