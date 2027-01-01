// The Task boards list of a project. The shape is in views.ts.
import { api } from './client';
import type { TaskBoardsDto } from './views';

export const taskBoardsKeys = {
  list: (projectId: string) => ['projects', projectId, 'task-boards'] as const,
};

export const getTaskBoards = (projectId: string) =>
  api.get<TaskBoardsDto>(`/api/projects/${encodeURIComponent(projectId)}/task-boards`);
