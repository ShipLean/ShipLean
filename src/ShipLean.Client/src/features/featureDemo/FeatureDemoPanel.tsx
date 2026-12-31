import { useMemo } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { showToast } from '../../components/toastStore';
import { useTouchShell } from '../../touch/useTouchShell';
import { DemoChapters } from '../demos/DemoChapters';
import { DemoPlayer } from '../demos/DemoPlayer';
import { DemoScript } from '../demos/DemoScript';
import { DemoYouTubeNotice } from '../demos/DemoYouTubeNotice';
import { newPlayerHandle } from '../demos/playerHandle';
import { FeatureDemoBand } from './FeatureDemoBand';
import { FeatureDemoCovered } from './FeatureDemoCovered';
import { FeatureDemoHeader } from './FeatureDemoHeader';
import {
  useFeatureDemo,
  useFeatureDemoRealtime,
  useRetryFeatureDemoYouTube,
} from './featureDemoApi';
import { featureDemoTestIds as ids } from './testIds';

/**
 * The Demo page: the Feature's header over the band; with a video, the player and script beside the chapters and what
 * is covered. On a phone it is one column, the script last.
 */
export function FeatureDemoPanel({ project, itemKey }: { project: ProjectDto; itemKey: string }) {
  const { touch } = useTouchShell();
  const query = useFeatureDemo(project.id, itemKey);
  useFeatureDemoRealtime(project.id, itemKey);
  const retry = useRetryFeatureDemoYouTube(project.id, itemKey);
  const player = useMemo(() => newPlayerHandle(), []);
  const demo = query.data;
  if (demo === undefined) {
    return query.isError ? (
      <div
        role="alert"
        className="flex flex-wrap items-center gap-3 rounded-panel border border-l-[3px] border-edge border-l-alert bg-panel px-3 py-2 text-[length:var(--text-sm)]"
      >
        <span className="min-w-60 flex-1 [overflow-wrap:anywhere]">
          Could not load the demo: {query.error.message}
        </span>
        <button
          type="button"
          data-testid={ids.featureDemoLoadRetry}
          onClick={() => void query.refetch()}
          className="h-7 rounded-control border border-edge bg-panel px-3 font-medium hover:bg-sunken touch:h-[var(--touch-target)]"
        >
          Retry
        </button>
      </div>
    ) : (
      <p className="text-ink-muted">Loading the demo</p>
    );
  }
  const notice = (
    <DemoYouTubeNotice
      youTube={demo.youTube}
      canRetry={demo.actions.canRetryYouTube}
      retrying={retry.isPending}
      onRetry={() =>
        retry.mutate(undefined, {
          onError: (failure) => showToast(failure.message, { tone: 'danger' }),
        })
      }
    />
  );
  return (
    <>
      <FeatureDemoHeader demo={demo} />
      <div
        data-testid={ids.featureDemoPanel}
        className="grid max-w-[1280px] grid-cols-[minmax(0,1fr)] content-start gap-3 touch:max-w-none"
      >
        <FeatureDemoBand demo={demo} projectId={project.id} itemKey={itemKey} />
        {demo.video !== null && (
          <div className="grid grid-cols-[minmax(0,1fr)_300px] grid-rows-[auto_1fr] items-start gap-x-4 gap-y-3 touch:grid-cols-[minmax(0,1fr)] touch:grid-rows-none">
            <div className="grid min-w-0 gap-2">
              <DemoPlayer
                video={demo.video}
                youTube={demo.youTube}
                title={demo.featureTitle}
                player={player}
                notice={touch ? notice : undefined}
              />
              {!touch && notice}
            </div>
            <div className="row-span-2 grid min-w-0 gap-3 touch:row-span-1">
              <DemoChapters chapters={demo.chapters} player={player} />
              <FeatureDemoCovered covered={demo.covered} total={demo.total} />
            </div>
            <DemoScript scriptHtml={demo.scriptHtml} />
          </div>
        )}
      </div>
    </>
  );
}
