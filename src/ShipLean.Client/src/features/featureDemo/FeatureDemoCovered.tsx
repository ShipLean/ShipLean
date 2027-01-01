import { Link, useLocation } from 'react-router-dom';
import type { FeatureDemoCoveredDto } from '@shiplean/core/api/featureDemos';
import { TypeIcon } from '../../components/TypeIcon';
import { featureDemoTestIds as ids } from './testIds';

/** The stories and bugs the demo covers, in the server's order. A Feature under the demo's own heads its items. */
export function FeatureDemoCovered({
  covered,
  total,
}: {
  covered: FeatureDemoCoveredDto[];
  total: number;
}) {
  const { pathname } = useLocation();
  return (
    <section
      aria-label="Stories and bugs covered"
      className="min-w-0 rounded-panel border border-edge bg-panel"
    >
      <header className="flex min-h-9 items-center gap-2 border-b border-edge px-3">
        <h2 className="text-[length:var(--text-base)] font-semibold">Stories and bugs covered</h2>
        <span className="text-[length:var(--text-xs)] text-ink-muted">{total}</span>
      </header>
      <ul
        data-testid={ids.featureDemoCovered}
        className="m-0 grid list-none grid-cols-[minmax(0,1fr)] gap-px p-1"
      >
        {covered.map((item) => {
          const group = item.type === 'feature';
          return (
            <li
              key={item.key}
              data-testid={group ? ids.featureDemoCoveredGroup : ids.featureDemoCoveredItem}
              className={`flex min-h-7.5 items-center gap-2 px-2 text-[length:var(--text-sm)] touch:min-h-[var(--touch-target)] ${group ? 'mt-1 border-t border-edge pt-1 font-semibold' : ''}`}
            >
              <TypeIcon type={item.type} />
              <span className="min-w-0 flex-1 [overflow-wrap:anywhere]">{item.title}</span>
              <Link
                to={item.url}
                state={{ backTo: pathname, backLabel: 'Demo' }}
                aria-label={`${item.key} ${item.title}`}
                className="font-[family-name:var(--font-mono)] text-[length:var(--text-xs)] font-normal whitespace-nowrap text-signal hover:underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:items-center"
              >
                {item.key}
              </Link>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
