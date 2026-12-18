import type { DesignSystemDto } from '@shiplean/core/api/design';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { designTestIds } from '../testIds';

// TODO: the Overview body (look, tiers, checks, the rail) replaces this stub.
export function DesignOverview({ design }: { project: ProjectDto; design: DesignSystemDto }) {
  return (
    <div data-testid={designTestIds.overviewBody} className="p-4">
      {design.system?.name}
    </div>
  );
}
