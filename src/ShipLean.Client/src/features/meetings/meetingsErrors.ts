import { ApiRequestError } from '@shiplean/core/api/client';

// The API refuses every meeting call of a project with Meetings off with this code (C#: ApiException.MeetingsDisabled).
export function isMeetingsDisabled(error: unknown): boolean {
  return error instanceof ApiRequestError && error.code === 'meetings_disabled';
}

export function isMeetingNotFound(error: unknown): boolean {
  return error instanceof ApiRequestError && error.code === 'not_found';
}
