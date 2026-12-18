import type { CausedRefDto } from '@shiplean/core/api/workItems';
import { useTouchShell } from '../../../touch/useTouchShell';
import { ItemLink } from '../../itemPeek/ItemLink';
import { workItemTestIds as ids } from '../testIds';
import { deskKey, deskRow, deskTitle } from './linkListClasses';

// A Bug that points at this Task with Caused by: read-only, its key and title. On desktop a row of the bordered list
// under a Caused heading (the label is then only for screen readers); at touch a loose row with the label in front.
export function CausedRow({ bug, projectKey }: { bug: CausedRefDto; projectKey: string }) {
  const { touch } = useTouchShell();
  return (
    <li
      data-testid={ids.linkCausedByRow}
      data-link-type="causedBy"
      className={
        touch
          ? 'flex items-center gap-2 text-[length:var(--text-sm)] touch:min-h-[var(--touch-target)]'
          : deskRow
      }
    >
      <span
        className={
          touch ? 'w-20 shrink-0 text-[length:var(--text-xs)] text-ink-muted touch:w-16' : 'sr-only'
        }
      >
        Caused
      </span>
      <ItemLink
        projectKey={projectKey}
        itemKey={bug.key}
        className={
          touch
            ? 'font-semibold text-signal hover:underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:items-center'
            : deskKey
        }
      >
        {bug.key}
      </ItemLink>
      <span
        className={
          touch
            ? 'truncate touch:min-w-0 touch:overflow-visible touch:whitespace-normal'
            : deskTitle
        }
        title={bug.title}
      >
        {bug.title}
      </span>
    </li>
  );
}
