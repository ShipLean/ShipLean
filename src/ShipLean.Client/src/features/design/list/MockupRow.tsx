import { Link } from 'react-router-dom';
import type { DesignMockupFeatureDto } from '@shiplean/core/api/design';
import { routePath } from '../../../routes';
import { MockupLabelPill } from '../MockupLabelPill';
import { MockupScreenImage } from '../MockupScreenImage';
import { PlayMark } from '../PlayMark';
import { designTestIds as ids } from '../testIds';
import { DesignMarkIcon } from '../../designReview/DesignMarkIcon';
import { designReviewTestIds } from '../../designReview/testIds';
import { useDesignReviewOn } from '../../feature/mockups/useDesignReviewOn';
import { mockupCounts } from './mockupsAddress';

/** One Feature with marked files: label, key, title, counts, last added and a film of its first screens. Shipped and Dropped rows have the shorter film; Dropped fades it. */
export function MockupRow({
  projectKey,
  feature,
}: {
  projectKey: string;
  feature: DesignMockupFeatureDto;
}) {
  const reviewOn = useDesignReviewOn({ key: projectKey });
  const chips = reviewOn ? (feature.designs ?? []) : [];
  const old = feature.label === 'shipped' || feature.label === 'dropped';
  const height = old ? 'h-[84px]' : 'h-[132px]';
  const more = feature.screenCount - feature.screens.length;
  return (
    <div
      data-testid={ids.listRow}
      data-key={feature.key}
      data-label={feature.label}
      className="grid grid-cols-[minmax(0,340px)_minmax(0,1fr)] items-center gap-[18px] border-b border-edge px-3.5 py-3 last:border-b-0 touch:grid-cols-1 touch:gap-3"
    >
      <div className="flex min-w-0 flex-col gap-1.5">
        <span className="flex flex-wrap items-center gap-2">
          <MockupLabelPill label={feature.label} testId={ids.listRowLabel} />
          <Link
            data-testid={ids.listRowKey}
            to={routePath('workItem', { key: projectKey, itemKey: feature.key })}
            className="font-mono text-[length:var(--text-sm)] text-ink-muted hover:underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:items-center"
          >
            {feature.key}
          </Link>
        </span>
        <Link
          data-testid={ids.listRowTitle}
          to={routePath('designMockup', { key: projectKey, itemKey: feature.key })}
          className="text-[length:var(--text-md)] font-semibold text-ink hover:underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:items-center"
        >
          {feature.title}
        </Link>
        <span
          data-testid={ids.listRowMeta}
          className="flex flex-wrap items-center gap-2 text-[length:var(--text-xs)] text-ink-muted"
        >
          <span>{mockupCounts(feature.screenCount, feature.pageCount)}</span>
          <span aria-hidden="true">·</span>
          <span>last added {feature.lastAddedLabel}</span>
        </span>
        {feature.demo ? (
          <Link
            data-testid={ids.listRowDemo}
            to={routePath('featureDemo', { key: projectKey, itemKey: feature.key })}
            aria-label={`Demo ${feature.demo.durationLabel}, ${feature.title}`}
            className="inline-flex max-w-full flex-wrap items-center gap-1.5 self-start rounded-md border border-edge px-2.5 py-1 text-[length:var(--text-sm)] text-ink hover:bg-signal-soft touch:min-h-[var(--touch-target)]"
          >
            <span className="text-signal">
              <PlayMark />
            </span>
            <span className="font-medium">Demo</span>
            <span className="text-ink-muted">{feature.demo.durationLabel}</span>
          </Link>
        ) : null}
        {chips.length > 0 ? (
          <span
            data-testid={designReviewTestIds.listDesignBadge}
            className="flex flex-wrap gap-1.5"
          >
            {chips.map((design) => (
              <Link
                key={design.id}
                data-testid={designReviewTestIds.listDesignChip}
                to={routePath(
                  'designMockup',
                  { key: projectKey, itemKey: feature.key },
                  { file: design.name },
                )}
                className="inline-flex max-w-full flex-wrap items-center gap-1.5 rounded-md border border-edge px-2.5 py-1 text-[length:var(--text-sm)] text-ink hover:bg-signal-soft touch:min-h-[var(--touch-target)]"
              >
                <span aria-hidden="true" className="text-signal">
                  <DesignMarkIcon />
                </span>
                <span className="truncate font-medium">{design.name}</span>
                <span
                  data-testid={designReviewTestIds.listDesignComments}
                  className="text-[length:var(--text-xs)] text-ink-muted"
                >
                  {design.openComments === 0 ? 'No open comments' : `${design.openComments} open`}
                </span>
                {design.toAnswer > 0 ? (
                  <span
                    data-testid={designReviewTestIds.listDesignToAnswer}
                    className="text-[length:var(--text-xs)] text-caution"
                  >
                    {design.toAnswer} to answer
                  </span>
                ) : null}
              </Link>
            ))}
          </span>
        ) : null}
      </div>
      <div
        data-testid={ids.listRowFilm}
        className={`flex gap-2 overflow-hidden touch:overflow-x-auto ${height} ${feature.label === 'dropped' ? 'opacity-55' : ''}`}
      >
        {feature.screens.map((screen) => (
          <MockupScreenImage
            key={screen.light.id}
            screen={screen}
            className={`${height} w-auto flex-none rounded-[6px] border border-edge`}
          />
        ))}
        {more > 0 ? (
          <Link
            data-testid={ids.listRowMore}
            to={routePath('designMockup', { key: projectKey, itemKey: feature.key })}
            className={`flex ${height} min-w-[60px] flex-none items-center justify-center rounded-[6px] border border-dashed border-edge px-4 text-[length:var(--text-sm)] text-ink-muted`}
          >
            +{more}
          </Link>
        ) : null}
      </div>
    </div>
  );
}
