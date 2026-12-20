import type { ProjectDto } from '@shiplean/core/api/projects';
import { ritualsTestIds } from '../testIds';

// TODO: the page for a project whose agent connection was removed (design/screens/rituals-blocked.light.png).
export function RitualsBlocked({
  project,
  canManage,
}: {
  project: ProjectDto;
  canManage: boolean;
}) {
  return (
    <div
      data-testid={ritualsTestIds.blocked}
      data-project-id={project.id}
      data-can-manage={String(canManage)}
    />
  );
}
