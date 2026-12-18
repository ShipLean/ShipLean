import { DesignTokens } from '../features/design/tokens/DesignTokens';
import { DesignSystemFrame } from '../features/design/system/DesignSystemFrame';
import { designTestIds } from '../features/design/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// Design › Tokens: the colours, logo and type of the project's design system.
export function DesignTokensPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.designTokens} testId={designTestIds.tokensPage}>
      {(project) => (
        <DesignSystemFrame project={project}>
          {(design) => <DesignTokens project={project} design={design} />}
        </DesignSystemFrame>
      )}
    </ProjectScreen>
  );
}
