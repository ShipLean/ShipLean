import type { RitualRunState } from '@shiplean/core/api/rituals';
import { ritualsTestIds } from '../testIds';

// TODO: the chip of a run's state with its colour and label (design/ship-2676-rituals.html, "Every state a run can have").
export function RunStateChip({ state }: { state: RitualRunState }) {
  return <span data-testid={ritualsTestIds.runStateChip} data-state={state} />;
}
