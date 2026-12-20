import type { ProjectDto } from '@shiplean/core/api/projects';
import { ritualsTestIds } from '../testIds';

// TODO: the page for a project with no rituals and its three starters (design/screens/rituals-empty.light.png).
export function RitualsEmpty({ project, canManage }: { project: ProjectDto; canManage: boolean }) {
  return (
    <div
      data-testid={ritualsTestIds.empty}
      data-project-id={project.id}
      data-can-manage={String(canManage)}
    />
  );
}
