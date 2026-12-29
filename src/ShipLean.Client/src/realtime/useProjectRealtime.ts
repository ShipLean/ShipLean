import { useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { projectByKeyKey, projectsKey } from '../queries/shared';
import { realtime } from './realtime';
import { useProjectByKey } from './useProjectByKey';

// Joins the project the key names for as long as the caller is mounted: resolves the key (the same query every screen
// shares), joins, and leaves when the key changes or the caller unmounts. After a reconnect, and once the project is first joined, every query of the
// project is invalidated, so what is on screen is read again.
export function useProjectRealtime(projectKey: string | undefined): void {
  const queryClient = useQueryClient();
  const { data } = useProjectByKey(projectKey);
  const projectId = data?.id;

  useEffect(() => {
    realtime.setInvalidator((id) => {
      const queryKey = ['projects', id];
      const count = queryClient.getQueryCache().findAll({ queryKey }).length;
      void queryClient.invalidateQueries({ queryKey });
      return count;
    });
  }, [queryClient]);

  useEffect(() => {
    if (projectId === undefined) return;
    realtime.setProject(projectId);
    return () => realtime.setProject(undefined);
  }, [projectId]);

  // The project's own fields, such as the estimate unit, are also read outside ['projects', id]: menus read the list,
  // the filter builder and board settings the by-key query. What hangs under the id is left to each screen's own events,
  // which wait for a move still on its way.
  useEffect(() => {
    if (projectKey === undefined) return undefined;
    return realtime.registerInvalidation('projectChanged', () => {
      void queryClient.invalidateQueries({ queryKey: projectsKey, exact: true });
      void queryClient.invalidateQueries({ queryKey: projectByKeyKey(projectKey) });
    });
  }, [projectKey, queryClient]);
}
