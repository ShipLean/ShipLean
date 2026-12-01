import { useQuery } from '@tanstack/react-query';
import { listMeetings, meetingsKeys, type MeetingFilter } from '@shiplean/core/api/meetings';

// The project's meetings for a filter, newest first.
export function useMeetings(projectId: string, filter: MeetingFilter = {}) {
  return useQuery({
    queryKey: meetingsKeys.list(projectId, filter),
    queryFn: () => listMeetings(projectId, filter),
  });
}
