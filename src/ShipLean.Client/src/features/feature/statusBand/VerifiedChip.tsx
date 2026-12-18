import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { useTouchShell } from '../../../touch/useTouchShell';
import { featureTestIds as ids } from '../testIds';

// Above 900px a round tinted chip (feature.html .vchip); at touch the square bordered chip it has always been.
const chipClass = (touch: boolean, stale: boolean): string => {
  if (touch)
    return `rounded-control border px-1.5 text-[length:var(--text-xs)] font-semibold ${
      stale ? 'border-caution text-caution' : 'border-edge bg-signal-soft text-good'
    }`;
  return `inline-flex h-[18px] items-center gap-1 rounded-full px-[7px] text-[length:var(--text-2xs)] font-semibold whitespace-nowrap ${
    stale
      ? 'bg-[color-mix(in_srgb,var(--color-warn)_22%,transparent)] text-caution'
      : 'bg-[color-mix(in_srgb,var(--color-ok)_18%,transparent)] text-good'
  }`;
};

// When the status was last written or confirmed, and who by. The label and staleness are the server's.
export function VerifiedChip({ verified }: { verified: WorkItemDto['statusVerified'] }) {
  const { touch } = useTouchShell();
  if (verified === null) {
    return (
      <span
        data-testid={ids.statusVerified}
        className="text-[length:var(--text-xs)] text-ink-muted"
      >
        Not verified yet
      </span>
    );
  }
  return (
    <>
      <span
        data-testid={ids.statusVerified}
        data-stale={verified.stale}
        className={chipClass(touch, verified.stale)}
      >
        {verified.stale ? '⚠' : '✓'} Verified {verified.atLabel}
      </span>
      <span
        data-testid={ids.statusVerifiedBy}
        className="text-[length:var(--text-xs)] text-ink-muted"
      >
        {verified.agent === null ? (verified.by?.name ?? '') : `${verified.agent} (agent)`}
        {verified.via === null ? null : (
          <>
            {' through '}
            <code className="font-[family-name:var(--font-mono)]">{verified.via}</code>
          </>
        )}
      </span>
    </>
  );
}
