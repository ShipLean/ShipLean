import type { ReactNode } from 'react';
import { Navigate } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { routePath } from '../../routes';
import { useWorkItem } from '../workItem/workItemApi';
import { isMeetingsDisabled } from './meetingsErrors';

// A meeting is never a work item form: /items/SHIP-n of a meeting key goes to the meeting page, which also shows the
// turned-off message when the project has Meetings off (the item read refuses a meeting key then).
export function MeetingKeyRedirect({
  project,
  itemKey,
  children,
}: {
  project: ProjectDto;
  itemKey: string;
  children: ReactNode;
}) {
  const item = useWorkItem(project.id, itemKey);
  if (item.data?.type.id === 'meeting' || isMeetingsDisabled(item.error)) {
    return (
      <Navigate replace to={routePath('meeting', { key: project.key, meetingKey: itemKey })} />
    );
  }
  return children;
}
