import type { MockupLabel } from '@shiplean/core/api/design';

const words: Record<MockupLabel, string> = {
  proposed: 'Proposed',
  inProgress: 'In progress',
  shipped: 'Shipped',
  dropped: 'Dropped',
};

// The dot and tint of each label (design/screens/design.css `.lab`).
const looks: Record<MockupLabel, string> = {
  proposed: 'bg-sunken before:bg-state-proposed',
  inProgress:
    'bg-[color-mix(in_srgb,var(--color-info)_16%,transparent)] before:bg-state-in-progress',
  shipped: 'bg-[color-mix(in_srgb,var(--color-ok)_18%,transparent)] before:bg-state-completed',
  dropped: 'bg-[color-mix(in_srgb,var(--color-danger)_14%,transparent)] before:bg-state-removed',
};

// A Feature's mock-up label: a pill with a coloured dot and its words.
export function MockupLabelPill({ label, testId }: { label: MockupLabel; testId?: string }) {
  return (
    <span
      data-testid={testId}
      data-label={label}
      className={`inline-flex h-5 items-center gap-[5px] whitespace-nowrap rounded-full px-2 text-[length:var(--text-xs)] font-semibold before:size-[7px] before:rounded-full before:content-[''] ${looks[label]}`}
    >
      {words[label]}
    </span>
  );
}
