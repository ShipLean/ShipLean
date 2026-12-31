import { useId } from 'react';
import { Link } from 'react-router-dom';
import type { FeatureDemoDto } from '@shiplean/core/api/featureDemos';
import { Chip } from '../../components/Chip';
import { showToast } from '../../components/toastStore';
import { routePath } from '../../routes';
import { useSprintsEnabled } from '../shell/useSprintsEnabled';
import { createButton } from './createButton';
import { useCreateFeatureDemo, useFeatureDemo, useFeatureDemoRealtime } from './featureDemoApi';
import { FEATURE_DEMO_LOOKS } from './featureDemoLooks';
import type { FeatureDemoSectionProps } from './FeatureDemoSectionProps';
import { featureDemoTestIds as ids } from './testIds';

const sectionClass = 'grid max-w-[920px] gap-2 rounded-md border border-edge bg-panel px-3 py-3';
const mutedClass = 'text-[length:var(--text-xs)] text-ink-muted [overflow-wrap:anywhere]';
const smallActionClass =
  'inline-flex items-center gap-1 rounded-sm border border-edge px-2 py-0.5 text-[length:var(--text-xs)] text-ink no-underline hover:border-signal hover:text-signal touch:min-h-[var(--touch-target)] touch:w-full touch:justify-center';

// The line beside the heading. With no video it is the whole section.
function note(demo: FeatureDemoDto): string {
  if (demo.video !== null) return 'A short video of what this Feature changed.';
  if (demo.status === 'none') {
    return 'No demo yet. An agent can record a short video of what this Feature changed.';
  }
  return demo.band.headline;
}

/**
 * The Feature page's Demo section: the video's facts and a way into the Demo page, or Create demo. With sprints on it
 * draws nothing until the demo is read; it draws nothing when the server says not to show it.
 */
export function FeatureDemoSection({ item, projectKey }: FeatureDemoSectionProps) {
  const query = useFeatureDemo(item.projectId, item.key, item.state.id);
  useFeatureDemoRealtime(item.projectId, item.key, item.id);
  const create = useCreateFeatureDemo(item.projectId, item.key);
  const sprintsEnabled = useSprintsEnabled();
  const demo = query.data;
  const reasonId = useId();
  if (demo === undefined) {
    // With sprints on the server may well say to show nothing, so nothing is drawn until it has answered. With them off
    // the section is always shown: it holds its place while it loads, and says so when it can't.
    if (sprintsEnabled) return null;
    return (
      <section data-testid={ids.featureDemoSection} className={sectionClass}>
        <h2 className="m-0 text-[length:var(--text-md)] font-semibold">Demo</h2>
        {query.isError ? (
          <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <p data-testid={ids.featureDemoSectionFailed} className={`m-0 ${mutedClass}`}>
              The demo could not be loaded.
            </p>
            <button
              type="button"
              data-testid={ids.featureDemoSectionRetry}
              onClick={() => void query.refetch()}
              className={`bg-panel ${smallActionClass}`}
            >
              Retry
            </button>
          </div>
        ) : (
          <div
            data-testid={ids.featureDemoSectionLoading}
            aria-label="Loading the demo"
            className="h-10 animate-pulse rounded bg-edge"
          />
        )}
      </section>
    );
  }
  if (!demo.show) return null;

  const { video, status, chapters, actions } = demo;
  const button = video === null && status === 'none' ? createButton(demo) : null;
  const hasPage = video !== null || (status !== 'none' && status !== 'notFinished');
  // A remake, or a video from before the Feature was reopened: the band's headline says so under the video's facts.
  const aside = video !== null && (status !== 'ready' || demo.fromBeforeReopen);
  return (
    <section data-testid={ids.featureDemoSection} className={sectionClass}>
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
        <h2 className="m-0 text-[length:var(--text-md)] font-semibold">Demo</h2>
        <span data-testid={ids.featureDemoSectionNote} className={`min-w-0 flex-1 ${mutedClass}`}>
          {note(demo)}
        </span>
        {hasPage && (
          <Link
            data-testid={ids.featureDemoSectionOpen}
            to={routePath('featureDemo', { key: projectKey, itemKey: item.key })}
            className={smallActionClass}
          >
            <span aria-hidden="true">⤢</span>
            Open demo
          </Link>
        )}
        {button !== null && (button.canPress || button.reason !== null) && (
          <button
            type="button"
            data-testid={ids.featureDemoSectionCreate}
            disabled={!button.canPress || create.isPending}
            aria-busy={create.isPending}
            aria-describedby={button.reason === null ? undefined : reasonId}
            onClick={() =>
              create.mutate(undefined, {
                onError: (failure) => showToast(failure.message, { tone: 'danger' }),
              })
            }
            className="h-7 rounded-control bg-signal px-3 text-[length:var(--text-sm)] font-semibold whitespace-nowrap text-signal-ink hover:brightness-[1.08] disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:brightness-100 touch:h-[var(--touch-target)] touch:w-full"
          >
            {actions.createLabel}
          </button>
        )}
      </div>
      {button !== null && button.reason !== null && (
        <p id={reasonId} data-testid={ids.featureDemoSectionReason} className={`m-0 ${mutedClass}`}>
          {button.reason}
        </p>
      )}
      {button !== null && actions.createWarning !== null && (
        <p className="m-0 text-[length:var(--text-sm)] text-caution">{actions.createWarning}</p>
      )}
      {video !== null && (
        <div
          data-testid={ids.featureDemoSectionFacts}
          className="flex flex-wrap items-center gap-x-2 gap-y-1 text-[length:var(--text-sm)]"
        >
          <Chip tone={FEATURE_DEMO_LOOKS[status].tone}>{FEATURE_DEMO_LOOKS[status].chip}</Chip>
          <span>
            {video.durationLabel} · {chapters.length}{' '}
            {chapters.length === 1 ? 'chapter' : 'chapters'}
          </span>
          <span className={`basis-full ${mutedClass}`}>{video.deliveredLabel}</span>
          {aside && (
            <span className="basis-full [overflow-wrap:anywhere]">{demo.band.headline}</span>
          )}
        </div>
      )}
    </section>
  );
}
