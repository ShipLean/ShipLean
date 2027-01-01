import { useMemo } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { pagesTestIds } from '../features/pages/testIds';
import type { TaskboardScope } from '../features/taskboard/taskboardScope';
import { TaskboardSettingsDialog } from '../features/taskboardSettings/TaskboardSettingsDialog';
import { useRefreshTaskboardOnSave } from '../features/taskboardSettings/useRefreshTaskboardOnSave';

export interface NoFeatureBoardSettingsSlotProps {
  project: ProjectDto;
  section: string | undefined;
  onSectionChange(section: string): void;
  onClose(): void;
}

// The Taskboard's settings dialog (the No Feature board has no settings of its own), open while the page has a `?settings=` section.
export function NoFeatureBoardSettingsSlot({
  project,
  section,
  onSectionChange,
  onClose,
}: NoFeatureBoardSettingsSlotProps) {
  const scope = useMemo<TaskboardScope>(
    () => ({ kind: 'noFeature', projectId: project.id }),
    [project.id],
  );
  useRefreshTaskboardOnSave(project.id, scope);
  return (
    <div data-testid={pagesTestIds.slotTaskboardSettings} className="min-h-px">
      {section === undefined ? null : (
        <TaskboardSettingsDialog
          projectId={project.id}
          section={section}
          onSectionChange={onSectionChange}
          onClose={onClose}
        />
      )}
    </div>
  );
}
