import { useMemo } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { SprintDto } from '@shiplean/core/api/sprints';
import { useTouchShell } from '../../touch/useTouchShell';
import { KpiTile } from '../sprints/backlog/KpiTile';
import { DemoChapters } from './DemoChapters';
import { DemoFeatures } from './DemoFeatures';
import { DemoPlayer } from './DemoPlayer';
import { DemoScript } from './DemoScript';
import { useSprintDemo, useSprintDemoRealtime } from './demosApi';
import { newPlayerHandle } from './playerHandle';
import { SprintDemoStatusBand } from './SprintDemoStatusBand';
import { SprintDemoYouTubeNotice } from './SprintDemoYouTubeNotice';
import { demosTestIds as ids } from './testIds';

/**
 * The Demo tab: the status band over the player and its side lists, then the script. On a phone the sprint's three numbers
 * sit above the band as one row of tiles (SHIP-1810 P7; a token project has no points, so only the Features one), and the YouTube notice moves between the player and its facts (P3).
 */
export function SprintDemoPanel({ project, sprint }: { project: ProjectDto; sprint: SprintDto }) {
  const { touch } = useTouchShell();
  const query = useSprintDemo(project.id, sprint.id);
  useSprintDemoRealtime(project.id, sprint.id);
  const player = useMemo(() => newPlayerHandle(), []);
  const demo = query.data;
  const points = project.estimateUnit !== 'tokens';
  return (
    <div
      data-testid={ids.demoPanel}
      className="grid max-w-[1280px] content-start gap-3 touch:max-w-none"
    >
      {demo === undefined ? (
        query.isError ? (
          <div
            role="alert"
            className="flex flex-wrap items-center gap-3 rounded-panel border border-l-[3px] border-edge border-l-alert bg-panel px-3 py-2 text-[length:var(--text-sm)]"
          >
            <span className="min-w-60 flex-1 [overflow-wrap:anywhere]">
              Could not load the demo: {query.error.message}
            </span>
            <button
              type="button"
              data-testid={ids.demoLoadRetry}
              onClick={() => void query.refetch()}
              className="h-7 rounded-control border border-edge bg-panel px-3 font-medium hover:bg-sunken touch:h-[var(--touch-target)]"
            >
              Retry
            </button>
          </div>
        ) : (
          <p className="text-ink-muted">Loading the demo</p>
        )
      ) : (
        <>
          {touch && (
            <div
              data-testid={ids.demoNumbers}
              className={`grid gap-1.5 ${points ? 'grid-cols-3' : 'grid-cols-1'}`}
            >
              {points && (
                <>
                  <KpiTile
                    testId={ids.demoNumberCommitted}
                    value={`${demo.numbers.committed}`}
                    label="Points committed"
                  />
                  <KpiTile
                    testId={ids.demoNumberCompleted}
                    value={`${demo.numbers.completed}`}
                    label="Points completed"
                  />
                </>
              )}
              <KpiTile
                testId={ids.demoNumberFeaturesMoved}
                value={`${demo.numbers.featuresMoved}`}
                label="Features moved"
              />
            </div>
          )}
          <SprintDemoStatusBand demo={demo} player={player} tokens={!points} />
          {demo.video !== null && (
            <>
              <div className="grid grid-cols-[minmax(0,1fr)_360px] items-start gap-4 touch:grid-cols-[minmax(0,1fr)]">
                <div className="grid min-w-0 gap-2">
                  <DemoPlayer
                    video={demo.video}
                    youTube={demo.youTube}
                    title={demo.sprintName}
                    player={player}
                    notice={
                      touch ? <SprintDemoYouTubeNotice demo={demo} player={player} /> : undefined
                    }
                  />
                  {!touch && <SprintDemoYouTubeNotice demo={demo} player={player} />}
                </div>
                <div className="grid min-w-0 gap-3">
                  <DemoChapters chapters={demo.chapters} player={player} />
                  <DemoFeatures demo={demo} player={player} />
                </div>
              </div>
              <DemoScript scriptHtml={demo.scriptHtml} />
            </>
          )}
        </>
      )}
    </div>
  );
}
