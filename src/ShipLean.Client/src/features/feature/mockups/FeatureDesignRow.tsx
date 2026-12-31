import { Link } from 'react-router-dom';
import type { MockupPageDto } from '@shiplean/core/api/design';
import { Chip } from '../../../components/Chip';
import { routePath } from '../../../routes';
import { DesignMarkIcon } from '../../designReview/DesignMarkIcon';
import { designReviewTestIds as ids } from '../../designReview/testIds';
import { openComments } from './mockupStripCopy';

// One design: its mark in the shape of a decision's D1 badge, its name and version, what is open on it, and Review.
export function FeatureDesignRow({
  design,
  projectKey,
  itemKey,
  showCounts,
}: {
  design: MockupPageDto;
  projectKey: string;
  itemKey: string;
  showCounts: boolean;
}) {
  return (
    <li
      data-testid={ids.featureDesignEntry}
      className="flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-edge/60 p-2 first:border-t-0"
    >
      <span
        aria-hidden="true"
        className="grid h-5 w-7 flex-none place-items-center rounded-sm border border-[color-mix(in_srgb,var(--color-purple)_55%,var(--color-border))] bg-[color-mix(in_srgb,var(--color-purple)_14%,var(--color-surface))] text-label-purple"
      >
        <DesignMarkIcon />
      </span>
      <span className="grid min-w-0 flex-[1_1_200px]">
        <span className="truncate font-semibold">{design.name}</span>
        {design.version ? (
          <span
            data-testid={ids.featureDesignVersion}
            className="truncate text-[length:var(--text-xs)] text-ink-muted"
          >
            {`v${design.version.version}`}
            {design.version.uploadedBy ? ` · ${design.version.uploadedBy}` : ''}
            {design.version.uploadedLabel ? `, ${design.version.uploadedLabel}` : ''}
          </span>
        ) : null}
      </span>
      {showCounts ? (
        <span className="flex items-center gap-1.5 text-[length:var(--text-sm)] text-ink-muted">
          <span data-testid={ids.featureDesignEntryComments}>
            {openComments(design.openComments)}
          </span>
          {design.toAnswer > 0 ? (
            <span data-testid={ids.featureDesignEntryToAnswer}>
              <Chip tone="warn">{design.toAnswer} to answer</Chip>
            </span>
          ) : null}
        </span>
      ) : null}
      <Link
        data-testid={ids.featureDesignReview}
        to={routePath('designMockup', { key: projectKey, itemKey }, { file: design.name })}
        className="ml-auto inline-flex h-7 items-center rounded-control border border-edge bg-panel px-2.5 text-[length:var(--text-sm)] font-medium text-ink hover:bg-signal-soft touch:h-[var(--touch-target)]"
      >
        Review
      </Link>
    </li>
  );
}
