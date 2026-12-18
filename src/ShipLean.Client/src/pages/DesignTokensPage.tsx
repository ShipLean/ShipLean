import type { ProjectDto } from '@shiplean/core/api/projects';
import { CopyTokensButton } from '../features/design/tokens/CopyTokensButton';
import { useDesignSystem } from '../features/design/designQueries';
import { DesignTokens } from '../features/design/tokens/DesignTokens';
import { DesignSystemFrame } from '../features/design/system/DesignSystemFrame';
import { designTestIds } from '../features/design/testIds';
import { pageRouteIds } from './pageRouteIds';
import { ProjectScreen } from './ProjectScreen';

// Design › Tokens: the colours, logo and type of the project's design system.
export function DesignTokensPage() {
  return (
    <ProjectScreen routeId={pageRouteIds.designTokens} testId={designTestIds.tokensPage}>
      {(project) => <TokensInFrame project={project} />}
    </ProjectScreen>
  );
}

// The bar's right slot needs the tokens.css text, read from the query the frame shares.
function TokensInFrame({ project }: { project: ProjectDto }) {
  const tokensCss = useDesignSystem(project.id).data?.system?.tokensCss;
  return (
    <DesignSystemFrame
      project={project}
      right={tokensCss === undefined ? null : <CopyTokensButton tokensCss={tokensCss} />}
    >
      {(design) => <DesignTokens project={project} design={design} />}
    </DesignSystemFrame>
  );
}
