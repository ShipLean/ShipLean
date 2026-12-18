import type { DesignSystemDto } from '@shiplean/core/api/design';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { designTestIds } from '../testIds';

// TODO: the Tokens body (roles, logo tiles, type, space, radius and shadow scales) replaces this stub.
export function DesignTokens({ design }: { project: ProjectDto; design: DesignSystemDto }) {
  return (
    <div data-testid={designTestIds.tokensBody} className="p-4">
      {design.system?.name}
    </div>
  );
}
