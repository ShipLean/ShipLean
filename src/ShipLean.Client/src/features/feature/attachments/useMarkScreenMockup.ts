import { useMutation, useQueryClient } from '@tanstack/react-query';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { setScreenMockup } from '@shiplean/core/api/design';
import { featureMockupsKey } from '../../design/designQueries';
import { workItemAttachmentsKey } from '../../workItem/workItemApi';

// Marks or unmarks one file as a screen mock-up, then refetches the rail and the Feature's mock-up strip.
export function useMarkScreenMockup(projectId: string, itemKey: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (attachment: AttachmentDto) =>
      setScreenMockup(attachment.id, !attachment.screenMockup),
    onSettled: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: workItemAttachmentsKey(projectId, itemKey) }),
        queryClient.invalidateQueries({ queryKey: featureMockupsKey(projectId, itemKey) }),
      ]),
  });
}
