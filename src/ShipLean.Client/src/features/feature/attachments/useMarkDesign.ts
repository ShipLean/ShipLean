import { useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '@shiplean/core/api/client';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { featureMockupsKey } from '../../design/designQueries';
import { workItemAttachmentsKey } from '../../workItem/workItemApi';

// Marks or unmarks one HTML page as a design to review (C4: POST api/attachments/{id}/design), then refetches the
// rail and the Feature's mock-up strip.
export function useMarkDesign(projectId: string, itemKey: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (attachment: AttachmentDto) =>
      api.post<AttachmentDto>(`/api/attachments/${encodeURIComponent(attachment.id)}/design`, {
        design: !attachment.design,
      }),
    onSettled: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: workItemAttachmentsKey(projectId, itemKey) }),
        queryClient.invalidateQueries({ queryKey: featureMockupsKey(projectId, itemKey) }),
      ]),
  });
}
