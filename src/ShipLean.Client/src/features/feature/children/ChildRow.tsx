import type { ChildSummaryDto } from '@shiplean/core/api/workItems';
import { EstimateMark } from '../../../components/estimate/EstimateMark';
import { StateDot } from '../../../components/StateDot';
import { useTouchShell } from '../../../touch/useTouchShell';
import { Avatar } from '../../../components/Avatar';
import { TypeIcon } from '../../../components/TypeIcon';
import { ItemLink } from '../../itemPeek/ItemLink';
import { featureTestIds as ids } from '../testIds';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';

// One story or bug: type icon, key, title (opens it), sprint or Backlog (touch only, not while sprints are off), state and assignee; in a token project its estimate, which
// on a phone sits at the end of the title line, above the assignee. Each is its own work item.
export function ChildRow({ child, projectKey }: { child: ChildSummaryDto; projectKey: string }) {
  const { touch } = useTouchShell();
  const { tokens } = child;
  const sprintsOn = useSprintsEnabled();
  return (
    <li
      data-testid={ids.childRow}
      data-key={child.key}
      className={`flex items-center gap-2 border-t border-edge px-2 py-1.5 text-[length:var(--text-sm)] first:border-t-0 touch:flex-wrap touch:items-start touch:gap-x-3 touch:gap-y-1 touch:px-3 touch:py-2 touch:[&>:last-child]:order-4 ${tokens ? 'touch:[&>:last-child]:ml-auto' : ''}`}
    >
      <TypeIcon type={child.type.id} />
      <span
        data-testid={ids.childKey}
        className="w-20 shrink-0 text-ink-muted touch:order-2 touch:ml-7 touch:w-auto"
      >
        {child.key}
      </span>
      {touch && sprintsOn ? (
        <span
          data-testid={ids.childSprint}
          className="min-w-0 max-w-[40%] truncate text-ink-muted touch:order-2"
        >
          {child.sprint?.name ?? 'Backlog'}
        </span>
      ) : null}
      <ItemLink
        testId={ids.childTitle}
        projectKey={projectKey}
        itemKey={child.key}
        className={`min-w-0 flex-1 truncate hover:text-signal hover:underline touch:order-1 touch:inline-flex touch:min-h-8 touch:items-center touch:whitespace-normal touch:break-words ${
          tokens ? 'touch:basis-[calc(100%-9.25rem)]' : 'touch:basis-[calc(100%-2.5rem)]'
        }`}
      >
        {child.title}
      </ItemLink>
      {tokens ? (
        <span className="w-28 shrink-0 text-right touch:order-1 touch:flex touch:min-h-8 touch:w-24 touch:items-center touch:justify-end">
          <EstimateMark tokens={tokens} type={child.type.id} />
        </span>
      ) : null}
      <span
        data-testid={ids.childState}
        className="w-24 shrink-0 text-ink-muted touch:order-3 touch:w-auto"
      >
        {touch ? (
          <StateDot category={child.state.category} name={child.state.name} />
        ) : (
          child.state.name
        )}
      </span>
      <Avatar {...(child.assignee ?? {})} />
    </li>
  );
}
