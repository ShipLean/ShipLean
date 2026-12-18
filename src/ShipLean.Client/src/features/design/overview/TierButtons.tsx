import type { DesignCheckState, DesignTierDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';

const pipClass: Record<DesignCheckState, string> = {
  pass: 'bg-good',
  fail: 'bg-alert',
  claimed: '',
  notReported: 'bg-sunken shadow-[inset_0_0_0_1px_var(--color-edge)]',
};

const hatched = {
  backgroundImage:
    'repeating-linear-gradient(120deg, var(--color-good) 0 3px, color-mix(in srgb, var(--color-good) 35%, transparent) 3px 6px)',
};

// The four tiers as buttons: passed of total, one pip per check, what the tier gives an agent.
export function TierButtons({
  tiers,
  chosen,
  onChoose,
}: {
  tiers: DesignTierDto[];
  chosen: string;
  onChoose: (id: string) => void;
}) {
  return (
    <div role="group" aria-label="Tiers" className="grid grid-cols-4 gap-2 touch:grid-cols-2">
      {tiers.map((tier) => (
        <button
          key={tier.id}
          type="button"
          data-testid={designTestIds.tierButton}
          data-tier={tier.id}
          aria-pressed={tier.id === chosen}
          onClick={() => onChoose(tier.id)}
          className="grid min-h-[44px] cursor-pointer content-start gap-1.5 rounded-md border border-edge bg-panel px-3 py-2.5 text-left text-ink hover:border-signal aria-pressed:border-signal aria-pressed:shadow-[0_0_0_1px_var(--color-signal)] touch:min-h-(--touch-target)"
        >
          <span className="flex items-center gap-1.5 font-semibold">
            <span className="font-normal text-ink-muted">{tier.id}</span>
            {tier.name}
            <span className="ml-auto tabular-nums">{`${tier.passed}/${tier.checks.length}`}</span>
          </span>
          <span className="flex gap-[3px]" aria-hidden="true">
            {tier.checks.map((check) => (
              <i
                key={check.id}
                className={`block h-1.5 flex-1 rounded-[3px] ${pipClass[check.state]}`}
                style={check.state === 'claimed' ? hatched : undefined}
              />
            ))}
          </span>
          <span className="text-[length:var(--text-xs)] text-ink-muted">{tier.what}</span>
        </button>
      ))}
    </div>
  );
}
