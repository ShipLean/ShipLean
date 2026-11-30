import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiRequestError } from '@shiplean/core/api/client';
import {
  updateMeeting,
  type MeetingDto,
  type UpdateMeetingRequest,
} from '@shiplean/core/api/meetings';

// A stale revision is an answer, not a failure: the caller shows `message` and the refetched meeting.
export type UpdateMeetingResult =
  { kind: 'saved'; meeting: MeetingDto } | { kind: 'conflict'; message: string };

// PATCH a meeting. Any other refusal throws (the mutation's error). Both reads of the meeting and every list refetch
// after a save or a conflict.
export function useUpdateMeeting(key: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (request: UpdateMeetingRequest): Promise<UpdateMeetingResult> => {
      try {
        return { kind: 'saved', meeting: await updateMeeting(key, request) };
      } catch (error) {
        if (error instanceof ApiRequestError && error.status === 409) {
          return { kind: 'conflict', message: error.message };
        }
        throw error;
      }
    },
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['meetings', key] }),
        queryClient.invalidateQueries({
          predicate: (query) =>
            query.queryKey[0] === 'projects' && query.queryKey[2] === 'meetings',
        }),
      ]);
    },
  });
}
