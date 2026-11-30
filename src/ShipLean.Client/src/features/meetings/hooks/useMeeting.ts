import { useQuery } from '@tanstack/react-query';
import { getMeeting, meetingsKeys } from '@shiplean/core/api/meetings';

// One meeting by key. The transcript only comes with `includeTranscript`.
export function useMeeting(key: string, includeTranscript = false) {
  return useQuery({
    queryKey: meetingsKeys.one(key, includeTranscript),
    queryFn: () => getMeeting(key, includeTranscript),
  });
}
