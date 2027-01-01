// The No Feature board: its read and its moves. A move conflicts as any board's does (ConflictDto, 409).
import { api } from './client';
import type { TaskboardMoveRequest, TaskboardMoveResultDto } from './taskboardMoves';
import type { NoFeatureBoardViewDto } from './views';

const noFeatureBoardPath = (projectId: string): string =>
  `/api/projects/${encodeURIComponent(projectId)}/no-feature-board`;

export const noFeatureBoardMovesPath = (projectId: string): string =>
  `${noFeatureBoardPath(projectId)}/moves`;

export const getNoFeatureBoard = (projectId: string) =>
  api.get<NoFeatureBoardViewDto>(noFeatureBoardPath(projectId));

export const moveOnNoFeatureBoard = (projectId: string, request: TaskboardMoveRequest) =>
  api.post<TaskboardMoveResultDto>(noFeatureBoardMovesPath(projectId), request);
