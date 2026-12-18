import type { ReactNode } from 'react';
import type { DesignSystemDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';

const pill =
  'inline-flex h-[22px] items-center whitespace-nowrap rounded-full px-[9px] text-[length:var(--text-xs)] font-semibold text-ink';

function pillText(design: DesignSystemDto): { text: string; tier: boolean } {
  if (design.system !== null)
    return { text: design.system.tierLabel, tier: design.system.tier > 0 };
  switch (design.status) {
    case 'noManifest':
      return { text: 'No manifest', tier: false };
    case 'broken':
      return { text: 'Can’t read it', tier: false };
    case 'unreadable':
      return { text: 'Can’t reach the repository', tier: false };
    default:
      return { text: 'Not read yet', tier: false };
  }
}

// The bar above both pages: the product's mark and name, the tier pill, where the reading came from, and a slot on the right.
export function SourceBar({ design, right }: { design: DesignSystemDto; right?: ReactNode }) {
  const source = design.source;
  if (source === null) return null;
  const { text, tier } = pillText(design);
  const mark = design.system?.logos.find((logo) => logo.key === 'mark')?.dataUri ?? null;
  const system = design.system;
  return (
    <div
      data-testid={designTestIds.sourceBar}
      className="flex flex-none items-center gap-2 border-b border-edge bg-panel px-4 py-2 touch:px-3"
    >
      <span className="flex min-w-0 items-center gap-2 text-[length:var(--text-sm)] text-ink-muted">
        {mark === null ? null : (
          <img
            data-testid={designTestIds.sourceMark}
            src={mark}
            alt=""
            className="size-[22px] rounded-[5px]"
          />
        )}
        {system === null ? null : (
          <b data-testid={designTestIds.sourceName} className="font-semibold text-ink">
            {system.name}
          </b>
        )}
        <span
          data-testid={designTestIds.tierPill}
          className={`${pill} ${tier ? 'bg-[color-mix(in_srgb,var(--color-ok)_18%,transparent)]' : 'bg-sunken'}`}
        >
          {text}
        </span>
        <span data-testid={designTestIds.sourceText} className="min-w-0 truncate touch:hidden">
          {system === null ? '' : 'from '}
          <span className={system === null ? '' : 'font-mono text-[length:var(--text-xs)]'}>
            {source.repo}
          </span>
          {` · ${source.branch}`}
          {source.sha === null ? null : (
            <>
              {' at '}
              <span className="font-mono text-[length:var(--text-xs)]">{source.sha}</span>
            </>
          )}
          {source.readLabel === null ? '' : ` · read ${source.readLabel}`}
        </span>
      </span>
      <span className="flex-1" />
      {right}
    </div>
  );
}
