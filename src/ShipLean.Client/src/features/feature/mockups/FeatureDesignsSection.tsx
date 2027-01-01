import { useState } from 'react';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { Chip } from '../../../components/Chip';
import { useFeatureMockups } from '../../design/designQueries';
import { designReviewTestIds as ids } from '../../designReview/testIds';
import { FeatureDesignRow } from './FeatureDesignRow';
import { openComments } from './mockupStripCopy';
import { useDesignOn } from './useDesignOn';
import { useDesignReviewOn } from './useDesignReviewOn';

// "Designs to review": the Feature's designs, straight under Decisions and questions and in the same closed panel (see
// DecisionsSection for its padding). Its left edge and tint are always purple, so a design is seen whatever its state;
// amber stays the colour of something to answer. It starts open and folds only by hand, because folding itself would
// hide the design. FeatureMockupsStrip reads the same query, refetches it and reports a failed load.
export function FeatureDesignsSection({ item, projectKey }: FeatureRegionProps) {
  const designOn = useDesignOn(item.projectId);
  const reviewOn = useDesignReviewOn({ id: item.projectId });
  const mockups = useFeatureMockups(item.projectId, item.key, designOn);
  const [folded, setFolded] = useState(false);
  if (!designOn || !reviewOn || !mockups.isSuccess) return null;
  const designs = mockups.data.pages.filter((page) => page.design);
  if (designs.length === 0) return null;
  const toAnswer = designs.reduce((sum, design) => sum + design.toAnswer, 0);
  const comments = designs.reduce((sum, design) => sum + design.openComments, 0);
  return (
    <section
      data-testid={ids.featureDesignStrip}
      aria-label="Designs to review"
      className={`grid min-w-0 grid-cols-[minmax(0,1fr)] gap-2 rounded-panel border border-l-[3px] border-edge border-l-label-purple bg-[color-mix(in_srgb,var(--color-purple)_7%,var(--color-surface))] -ml-4 pr-4 pl-[13px] touch:ml-0 touch:pr-3 touch:pl-3 ${
        folded ? 'py-2' : 'py-3'
      }`}
    >
      <header className="flex min-h-6 flex-wrap items-center gap-2">
        <button
          type="button"
          data-testid={ids.featureDesignFold}
          aria-expanded={!folded}
          aria-label={`${folded ? 'Show' : 'Fold'} designs to review`}
          className="size-[22px] rounded-control text-[length:var(--text-xs)] text-ink-muted hover:bg-signal-soft touch:size-8"
          onClick={() => setFolded(!folded)}
        >
          {folded ? '▸' : '▾'}
        </button>
        <h2 className="text-[length:var(--text-md)] font-semibold">Designs to review</h2>
        <span
          data-testid={ids.featureDesignCount}
          className="text-[length:var(--text-xs)] text-ink-muted tabular-nums"
        >
          {designs.length}
        </span>
        {toAnswer > 0 ? (
          <span data-testid={ids.featureDesignToAnswer}>
            <Chip tone="warn">{toAnswer} to answer</Chip>
          </span>
        ) : null}
        <span
          data-testid={folded ? ids.featureDesignNames : ids.featureDesignComments}
          className="min-w-0 text-[length:var(--text-sm)] break-words text-ink-muted"
        >
          {folded ? designs.map((design) => design.name).join(', ') : openComments(comments)}
        </span>
      </header>
      {folded ? null : (
        <ul className="m-0 grid list-none grid-cols-[minmax(0,1fr)] rounded-panel border border-edge bg-panel p-0">
          {designs.map((design) => (
            <FeatureDesignRow
              key={design.id}
              design={design}
              projectKey={projectKey}
              itemKey={item.key}
              // One design's counts are already in the header.
              showCounts={designs.length > 1}
            />
          ))}
        </ul>
      )}
    </section>
  );
}
