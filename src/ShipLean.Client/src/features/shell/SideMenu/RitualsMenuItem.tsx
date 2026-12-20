import { routePath } from '../../../routes';
import { useRitualMark } from '../../rituals/ritualQueries';
import { ritualsTestIds } from '../../rituals/testIds';
import { NavItem } from './NavItem';
import { RitualsIcon } from './RitualsIcon';

// The Rituals item, shown only while the project has Rituals on, so the mark is read only then (D10). The mark counts the
// rituals that wait for an answer or have a failed, stale or blocked run an admin has not opened (D13); it is hidden at 0.
export function RitualsMenuItem({
  projectId,
  projectKey,
  active,
}: {
  projectId: string;
  projectKey: string;
  active: boolean;
}) {
  const count = useRitualMark(projectId).data?.count ?? 0;
  return (
    <NavItem
      icon={<RitualsIcon />}
      testId={ritualsTestIds.menuItem}
      to={routePath('rituals', { key: projectKey })}
      active={active}
    >
      <span className="flex-1">Rituals</span>
      {count > 0 ? (
        <span
          data-testid={ritualsTestIds.menuMark}
          className="min-w-4 rounded-full bg-alert px-1 text-center text-[length:var(--text-2xs)] leading-4 font-semibold text-white"
        >
          {count}
        </span>
      ) : null}
    </NavItem>
  );
}
