import { useState } from 'react';
import { Link } from 'react-router-dom';
import { postBoardOpenedFromItem } from '@shiplean/core/api/usageApi';
import { Chip } from '../../../components/Chip';
import { routePath } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import { useChildEvents } from '../../workItem/tasks/useChildEvents';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { featureTestIds as ids } from '../testIds';
import { AddChildForm, type ChildKind } from './AddChildForm';
import { ChildRow } from './ChildRow';
import { closedCount, storiesAndBugsOf } from './storiesAndBugs';

const touchButtonClass =
  'inline-flex h-[var(--touch-target)] items-center rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] text-ink active:bg-signal-soft';

// The Feature's stories and bugs, open first. Each is its own work item; real-time child changes refetch the Feature.
export function StoriesAndBugs({ item, projectKey }: FeatureRegionProps) {
  useChildEvents(item.projectId, item.key, item);
  const { touch } = useTouchShell();
  const [adding, setAdding] = useState<ChildKind | null>(null);
  const children = storiesAndBugsOf(item.children);
  const { closed, total } = closedCount(item.children);
  return (
    <section
      data-testid={ids.storiesAndBugs}
      aria-label="Stories and bugs"
      className="grid grid-cols-[minmax(0,1fr)] gap-2"
    >
      <header className="flex items-center gap-2 touch:flex-wrap">
        <h2 className="text-[length:var(--text-md)] font-semibold">Stories and bugs</h2>
        <span data-testid={ids.childrenCount}>
          <Chip tone={total > 0 && closed === total ? 'ok' : 'muted'}>
            {closed}/{total}
          </Chip>
        </span>
        <span className="text-[length:var(--text-xs)] text-ink-muted">
          Each is its own work item
        </span>
        <span className="flex-1" />
        {touch ? (
          <>
            <button
              type="button"
              data-testid={ids.childAddStory}
              className={touchButtonClass}
              onClick={() => setAdding('story')}
            >
              + User story
            </button>
            <button
              type="button"
              data-testid={ids.childAddBug}
              className={touchButtonClass}
              onClick={() => setAdding('bug')}
            >
              + Bug
            </button>
          </>
        ) : null}
        <Link
          data-testid={ids.taskBoardLink}
          to={routePath('featureBoard', { key: projectKey, itemKey: item.key })}
          onClick={() =>
            void postBoardOpenedFromItem(item.projectId, 'featureStories').catch(() => undefined)
          }
          className={
            touch
              ? touchButtonClass
              : 'text-[length:var(--text-sm)] hover:text-signal hover:underline'
          }
        >
          {touch ? '▦ Task board' : 'Task board'}
        </Link>
      </header>
      <div className="rounded-control border border-edge bg-panel">
        {children.length === 0 ? (
          <p
            data-testid={ids.childrenEmpty}
            className="m-0 p-3 text-center text-[length:var(--text-sm)] text-ink-muted"
          >
            No stories or bugs yet. Add them from the backlog.
          </p>
        ) : (
          <ul className="m-0 grid list-none grid-cols-[minmax(0,1fr)] p-0">
            {children.map((child) => (
              <ChildRow key={child.id} child={child} projectKey={projectKey} />
            ))}
          </ul>
        )}
        {adding === null ? null : (
          <AddChildForm
            key={adding}
            projectId={item.projectId}
            featureKey={item.key}
            featureId={item.id}
            kind={adding}
            onClose={() => setAdding(null)}
          />
        )}
      </div>
    </section>
  );
}
