import { useQuery } from '@tanstack/react-query';
import { getTaskBoards, taskBoardsKeys } from '@shiplean/core/api/taskBoards';

export const useTaskBoards = (projectId: string) =>
  useQuery({
    queryKey: taskBoardsKeys.list(projectId),
    queryFn: () => getTaskBoards(projectId),
  });
