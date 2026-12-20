import type { RitualRunState } from '@shiplean/core/api/rituals';
import { Chip, type ChipTone } from '../../../components/Chip';
import { ritualsTestIds } from '../testIds';

// The nine states of a run (design/ship-2676-rituals.html, "Every state a run can have"). The word is always shown: the tone
// helps, but a state is never told by colour alone.
const chips: Record<RitualRunState, { label: string; tone: ChipTone }> = {
  starting: { label: 'Starting', tone: 'muted' },
  working: { label: 'Working', tone: 'accent' },
  needsInput: { label: 'Needs input', tone: 'warn' },
  completed: { label: 'Completed', tone: 'ok' },
  failed: { label: 'Failed', tone: 'danger' },
  stale: { label: 'Stale', tone: 'warn' },
  canceled: { label: 'Canceled', tone: 'muted' },
  skipped: { label: 'Skipped', tone: 'muted' },
  blocked: { label: 'Blocked', tone: 'danger' },
};

export function RunStateChip({ state }: { state: RitualRunState }) {
  const { label, tone } = chips[state];
  return (
    <span
      data-testid={ritualsTestIds.runStateChip}
      data-state={state}
      className="inline-flex flex-none"
    >
      <Chip tone={tone}>{label}</Chip>
    </span>
  );
}
