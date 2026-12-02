import { importTestIds as ids } from '../testIds';

export function NewChip() {
  return (
    <span
      data-testid={ids.mappingNewChip}
      className="rounded-full bg-signal-soft px-[7px] text-[length:var(--text-xs)] font-medium text-ink"
    >
      new since last run
    </span>
  );
}
