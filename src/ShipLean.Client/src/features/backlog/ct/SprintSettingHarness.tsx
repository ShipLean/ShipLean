import { useQueryClient } from '@tanstack/react-query';
import { Route, Routes } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { projectsKey } from '../../../queries/shared';
import { ListMode } from '../list/ListMode';

// CT-only: the list, and a button that reads the project list again, as a projectChanged event does.
export function SprintSettingHarness({ project }: { project: ProjectDto }) {
  const client = useQueryClient();
  return (
    <>
      <button
        type="button"
        data-testid="harness-reload-projects"
        onClick={() => void client.invalidateQueries({ queryKey: projectsKey })}
      >
        Reload projects
      </button>
      <Routes>
        <Route path="/p/:key/backlogs/stories" element={<ListMode project={project} />} />
      </Routes>
    </>
  );
}
