import type { ProjectSummaryDto } from '@shiplean/core/api/projects';
import { routePath } from '../../../routes';
import { usePromptMark } from '../../prompts/usePromptMark';
import { shellTestIds as ids } from '../testIds';
import { NavItem } from './NavItem';

const words = (count: number) =>
  count === 1 ? '1 prompt has a ShipLean update' : `${count} prompts have a ShipLean update`;

// The Ways of working item. An admin also sees how many customised prompts have a ShipLean update (hidden at 0); only
// an admin can deal with one, so nobody else reads the mark.
export function WaysOfWorkingMenuItem({
  project,
  projectKey,
  active,
}: {
  project: ProjectSummaryDto | undefined;
  projectKey: string;
  active: boolean;
}) {
  const count = usePromptMark(project?.id ?? '', project?.role === 'admin').data?.count ?? 0;
  const label = count > 0 ? words(count) : undefined;
  return (
    <NavItem
      icon="✎"
      testId={ids.navWaysOfWorking}
      to={routePath('waysOfWorking', { key: projectKey })}
      active={active}
      title={label}
    >
      Ways of working
      {label ? (
        <span
          data-testid={ids.navWaysOfWorkingMark}
          role="img"
          aria-label={label}
          className="ml-auto h-[18px] min-w-[18px] flex-none rounded-full bg-alert px-[5px] text-center text-[length:var(--text-xs)] leading-[18px] font-bold text-signal-ink"
        >
          {count}
        </span>
      ) : null}
    </NavItem>
  );
}
