import { useLocation } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { BacklogSlots } from '../../../pages/BacklogSlots';

function Address() {
  const { pathname, search } = useLocation();
  return <output data-testid="harness-address">{pathname + search}</output>;
}

// CT-only: the Stories backlog page's slots, with the address they are open at.
export function BacklogPageHarness({ project }: { project: ProjectDto }) {
  return (
    <>
      <Address />
      <BacklogSlots project={project} level="stories" />
    </>
  );
}
