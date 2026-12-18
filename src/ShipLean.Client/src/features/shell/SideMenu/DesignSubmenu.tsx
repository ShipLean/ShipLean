import { routePath, type MatchedRoute } from '../../../routes';
import { designTestIds } from '../../design/testIds';
import { NavItem } from './NavItem';

// Under Design: Overview, Tokens and Mock-ups.
export function DesignSubmenu({
  projectKey,
  route,
}: {
  projectKey: string;
  route: MatchedRoute | undefined;
}) {
  return (
    <>
      <NavItem
        sub
        testId={designTestIds.navOverview}
        to={routePath('designOverview', { key: projectKey })}
        active={route?.id === 'designOverview'}
      >
        Overview
      </NavItem>
      <NavItem
        sub
        testId={designTestIds.navTokens}
        to={routePath('designTokens', { key: projectKey })}
        active={route?.id === 'designTokens'}
      >
        Tokens
      </NavItem>
      <NavItem
        sub
        testId={designTestIds.navMockups}
        to={routePath('designMockups', { key: projectKey })}
        active={route?.id === 'designMockups' || route?.id === 'designMockup'}
      >
        Mock-ups
      </NavItem>
    </>
  );
}
