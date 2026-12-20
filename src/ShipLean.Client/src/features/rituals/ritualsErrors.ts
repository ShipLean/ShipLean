import { ApiRequestError } from '@shiplean/core/api/client';

// The API refuses every ritual call of a project with Rituals off with this code (C#: ApiException.RitualsDisabled).
export function isRitualsDisabled(error: unknown): boolean {
  return error instanceof ApiRequestError && error.code === 'rituals_disabled';
}

export function isRitualNotFound(error: unknown): boolean {
  return error instanceof ApiRequestError && error.code === 'not_found';
}
