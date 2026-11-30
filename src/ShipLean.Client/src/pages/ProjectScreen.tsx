import { useQuery } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { useParams } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { ItemPeekHost } from '../features/itemPeek/ItemPeekHost';
import { UnsavedGuardHost } from '../features/workItem/form/UnsavedGuardHost';
import { useScreenPresence } from '../realtime';
import { ScreenViewReporter } from '../realtime/ScreenViewReporter';
import type { RouteId } from '../routes';
import { projectByKeyQuery } from './projectQueries';
import { QueryFailure } from './QueryFailure';

interface ProjectScreenProps {
  routeId: RouteId;
  testId: string;
  // The sprint tabs' 12px side gutter at touch (design sprint-backlog.html, --m-pad); other pages keep 16px.
  tightGutter?: boolean;
  // A page whose columns scroll on their own (the meeting page): the screen is as tall as the main area, so a child
  // can flex to fill it. On a phone the page flows and scrolls as a whole, as every page does.
  fill?: boolean;
  children: (project: ProjectDto) => ReactNode;
}

// The root of every project page: reports presence, resolves the project the URL's key names (not found when it does
// not exist or you are not a member) and hands it to the page's layout.
export function ProjectScreen({
  routeId,
  testId,
  tightGutter = false,
  fill = false,
  children,
}: ProjectScreenProps) {
  useScreenPresence(routeId);
  const { key = '' } = useParams();
  const project = useQuery(projectByKeyQuery(key));
  // A failed refetch keeps the data it has: the page stays up (its slots hold drafts and dialogs) and the failure
  // state is only for a page that never loaded.
  if (project.data === undefined) {
    return project.isError ? <QueryFailure error={project.error} /> : null;
  }
  const gutter = tightGutter ? 'p-4 touch:p-3' : 'p-4';
  return (
    <div
      data-testid={testId}
      className={fill ? `flex h-full flex-col ${gutter} touch:block touch:h-auto` : gutter}
    >
      <ScreenViewReporter routeId={routeId} projectId={project.data.id} />
      {children(project.data)}
      <UnsavedGuardHost />
      <ItemPeekHost project={project.data} />
    </div>
  );
}
