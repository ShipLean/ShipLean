import { Navigate, useLocation } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { useProjects } from '../features/shell/useShellQueries';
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
  const asked = useRouteQuery().mode ?? 'list';
  const sprintsOn = useSprintsEnabled();
  const listed = useProjects().data !== undefined;
  const { pathname, search, state } = useLocation();
  // Without sprints there is no Planning mode: its address opens the list. A remembered "off" can be out of date, so
  // while the projects load the list is drawn and the address is kept.
  const noPlanning = !sprintsOn && asked === 'planning';
  if (noPlanning && listed) {
    const rest = new URLSearchParams(search);
    rest.delete('mode');
    return <Navigate replace to={{ pathname, search: rest.toString() }} state={state} />;
  }
  const slots = backlogSlots(project, level, noPlanning ? 'list' : asked);
  return (
    <TouchSelectModeProvider>
      {slots.levelBacklog && <LevelBacklogSlot {...slots.levelBacklog} />}
      {slots.listMode && <ListModeSlot {...slots.listMode} />}
      {slots.planningMode && <PlanningModeSlot {...slots.planningMode} />}
      {slots.treeMode && <TreeModeSlot {...slots.treeMode} />}
    </TouchSelectModeProvider>
  );
}
