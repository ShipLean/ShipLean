import { ApiRequestError } from '@shiplean/core/api/client';

// The API refuses every Design read of a project with Design off with this code (C#: ApiException.DesignDisabled).
export function isDesignDisabled(error: unknown): boolean {
  return error instanceof ApiRequestError && error.code === 'design_disabled';
}
