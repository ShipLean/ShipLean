import { Navigate, useLocation } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useSprintsEnabled } from '../features/shell/useSprintsEnabled';
import { TouchSelectModeProvider } from '../features/backlog/touch/selectMode';
import type { Level } from '../routes';
import { LevelBacklogSlot } from '../slots/LevelBacklogSlot';
import { ListModeSlot } from '../slots/ListModeSlot';
import { PlanningModeSlot } from '../slots/PlanningModeSlot';
import { TreeModeSlot } from '../slots/TreeModeSlot';
import { backlogSlots } from './backlogSlots';
import { useRouteQuery } from './useRouteQuery';

// The slots of a backlog page, under the touch Select mode they share.
export function BacklogSlots({ project, level }: { project: ProjectDto; level: Level }) {
  const mode = useRouteQuery().mode ?? 'list';
  const sprintsOn = useSprintsEnabled();
  const { pathname, search, state } = useLocation();
  // Without sprints there is no Planning mode: its address opens the list.
  if (!sprintsOn && mode === 'planning') {
    const rest = new URLSearchParams(search);
    rest.delete('mode');
    return <Navigate replace to={{ pathname, search: rest.toString() }} state={state} />;
  }
  const slots = backlogSlots(project, level, mode);
  return (
    <TouchSelectModeProvider>
      {slots.levelBacklog && <LevelBacklogSlot {...slots.levelBacklog} />}
      {slots.listMode && <ListModeSlot {...slots.listMode} />}
      {slots.planningMode && <PlanningModeSlot {...slots.planningMode} />}
      {slots.treeMode && <TreeModeSlot {...slots.treeMode} />}
    </TouchSelectModeProvider>
  );
}
