import { Link } from 'react-router-dom';
import type { TaskBoardsDto } from '@shiplean/core/api/views';
import { SplitBar } from '../../components/SplitBar';
import { routePath } from '../../routes';
import { barOf, looseTasksText, type RowNumbers } from './rowText';
import { taskBoardsTestIds as ids } from './testIds';
import { TokenNumbers } from './TokenNumbers';

const panel =
  'grid min-h-[var(--touch-target)] content-center gap-1.5 rounded-panel border border-edge bg-panel p-3 text-ink no-underline';
const muted = 'text-[length:var(--text-xs)] text-ink-muted';

function Short({ numbers }: { numbers: RowNumbers }) {
  if (numbers.tokens) return <TokenNumbers tokens={numbers.tokens} />;
  return numbers.pointsTotal === null ? (
    <>
      {numbers.storiesClosed}/{numbers.storiesTotal} closed
    </>
  ) : (
    <>
      {numbers.pointsDone ?? 0}/{numbers.pointsTotal} pts
    </>
  );
}

/** The phone's list: one panel per Feature with its bar, then the work with no Feature. Each panel opens its board. */
export function TaskBoardsList({
  projectKey,
  boards,
  onOpenFeature,
}: {
  projectKey: string;
  boards: TaskBoardsDto;
  onOpenFeature: () => void;
}) {
  const { features, noFeature } = boards;
  return (
    <div data-testid={ids.list} className="grid min-w-0 gap-2">
      {features.map((feature) => (
        <Link
          key={feature.key}
          data-testid={ids.row}
          data-item={feature.key}
          to={routePath('featureBoard', { key: projectKey, itemKey: feature.key })}
          onClick={onOpenFeature}
          className={panel}
        >
          <span className="min-w-0 break-words">
            <span data-testid={ids.rowTitle}>{feature.title}</span>{' '}
            <span data-testid={ids.estimate} className={muted}>
              <Short numbers={feature} />
            </span>
          </span>
          <SplitBar {...barOf(feature)} />
        </Link>
      ))}
      <Link
        data-testid={ids.noFeature}
        to={routePath('noFeatureBoard', { key: projectKey })}
        className={panel}
      >
        <span>
          No Feature{' '}
          <span data-testid={ids.estimate} className={muted}>
            <Short numbers={noFeature} />
            {noFeature.looseTasks > 0 ? ` · ${looseTasksText(noFeature.looseTasks)}` : null}
          </span>
        </span>
      </Link>
    </div>
  );
}
