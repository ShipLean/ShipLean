import type { MouseEvent, ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import type { TaskBoardsDto } from '@shiplean/core/api/views';
import { SplitBar } from '../../components/SplitBar';
import { StateDot } from '../../components/StateDot';
import { TypeIcon } from '../../components/TypeIcon';
import { routePath } from '../../routes';
import { barOf, featuresUnderText, looseTasksText, type RowNumbers } from './rowText';
import { taskBoardsTestIds as ids } from './testIds';
import { TokenNumbers } from './TokenNumbers';

const head =
  'bg-sunken px-2.5 py-1.5 text-left text-[length:var(--text-xs)] font-semibold whitespace-nowrap text-ink-muted';
const cell = 'border-t border-edge px-2.5 py-2 align-middle text-[length:var(--text-sm)]';
const row = 'cursor-pointer hover:bg-sunken';

function Estimate({ numbers }: { numbers: RowNumbers }) {
  return (
    <td data-testid={ids.estimate} className={cell}>
      <div className="grid gap-1">
        {numbers.tokens ? <TokenNumbers tokens={numbers.tokens} /> : null}
        {numbers.pointsTotal === null ? null : (
          <span>
            {numbers.pointsDone ?? 0} of {numbers.pointsTotal}
          </span>
        )}
        <SplitBar {...barOf(numbers)} />
      </div>
    </td>
  );
}

function Stories({ numbers, children }: { numbers: RowNumbers; children?: ReactNode }) {
  return (
    <td data-testid={ids.stories} className={`${cell} whitespace-nowrap`}>
      {numbers.storiesClosed} of {numbers.storiesTotal} closed
      {children}
    </td>
  );
}

/** One row per Feature, then the work with no Feature. A click anywhere on a row opens its board; the link in it does the same for the keyboard. */
export function TaskBoardsTable({
  projectKey,
  boards,
  onOpenFeature,
}: {
  projectKey: string;
  boards: TaskBoardsDto;
  onOpenFeature: () => void;
}) {
  const navigate = useNavigate();
  const { features, noFeature } = boards;
  const noFeaturePath = routePath('noFeatureBoard', { key: projectKey });
  // A click on the link itself is the link's: it also opens in a new tab.
  const open = (event: MouseEvent, path: string, opened?: () => void) => {
    if ((event.target as Element).closest('a')) return;
    opened?.();
    navigate(path);
  };
  return (
    <div className="overflow-x-auto rounded-panel border border-edge bg-panel">
      <table data-testid={ids.table} className="w-full border-collapse">
        <thead>
          <tr>
            <th className={`${head} w-2/5`}>Feature</th>
            <th className={head}>State</th>
            <th className={head}>Stories and bugs</th>
            <th className={`${head} w-1/4`}>{noFeature.tokens ? 'Tokens' : 'Points'}</th>
          </tr>
        </thead>
        <tbody>
          {features.map((feature) => {
            const path = routePath('featureBoard', { key: projectKey, itemKey: feature.key });
            return (
              <tr
                key={feature.key}
                data-testid={ids.row}
                data-item={feature.key}
                className={row}
                onClick={(event) => open(event, path, onOpenFeature)}
              >
                <td className={cell}>
                  <span className="flex items-start gap-1.5">
                    <TypeIcon type="feature" />
                    <span className="min-w-0 break-words">
                      <Link
                        data-testid={ids.rowTitle}
                        to={path}
                        onClick={onOpenFeature}
                        className="font-medium text-ink no-underline hover:text-signal hover:underline"
                      >
                        {feature.title}
                      </Link>{' '}
                      <span className="text-[length:var(--text-xs)] text-ink-muted">
                        {feature.key}
                        {feature.featuresUnder > 0
                          ? ` · ${featuresUnderText(feature.featuresUnder)}`
                          : ''}
                      </span>
                    </span>
                  </span>
                </td>
                <td className={cell}>
                  <StateDot category={feature.state.category} name={feature.state.name} />
                </td>
                <Stories numbers={feature} />
                <Estimate numbers={feature} />
              </tr>
            );
          })}
          <tr
            data-testid={ids.noFeature}
            className={row}
            onClick={(event) => open(event, noFeaturePath)}
          >
            <td className={cell}>
              <span className="font-medium">No Feature</span>{' '}
              <Link
                data-testid={ids.noFeatureOpen}
                to={noFeaturePath}
                aria-label="Open the No Feature board"
                className="text-signal"
              >
                Open
              </Link>
            </td>
            <td className={cell} />
            <Stories numbers={noFeature}>
              {noFeature.looseTasks > 0 ? ` · ${looseTasksText(noFeature.looseTasks)}` : null}
            </Stories>
            <Estimate numbers={noFeature} />
          </tr>
        </tbody>
      </table>
    </div>
  );
}
