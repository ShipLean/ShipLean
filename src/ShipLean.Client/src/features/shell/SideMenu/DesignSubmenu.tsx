import { routePath, type MatchedRoute } from '../../../routes';
import { designTestIds } from '../../design/testIds';
import { NavItem } from './NavItem';

// Under Design: Mock-ups, the one view of this increment.
export function DesignSubmenu({
  projectKey,
  route,
}: {
  projectKey: string;
  route: MatchedRoute | undefined;
}) {
  return (
    <NavItem
      sub
      testId={designTestIds.navMockups}
      to={routePath('designMockups', { key: projectKey })}
      active={route?.id === 'designMockups' || route?.id === 'designMockup'}
    >
      Mock-ups
    </NavItem>
  );
}
