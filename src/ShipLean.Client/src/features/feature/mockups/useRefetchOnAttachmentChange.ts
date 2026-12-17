import { useEffect, useRef } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { fetchAttachments, workItemAttachmentsKey } from '../../workItem/workItemApi';
import { featureMockupsKey } from '../../design/designQueries';

/**
 * Refetches the Feature's mock-ups when its attachments list changes (a file added, archived or marked). The attach
 * dialog and the rail only invalidate that list, so the strip follows its data, not their query keys.
 */
export function useRefetchOnAttachmentChange(
  projectId: string,
  itemKey: string,
  itemId: string,
  enabled: boolean,
) {
  const client = useQueryClient();
  const attachments = useQuery({
    queryKey: workItemAttachmentsKey(projectId, itemKey),
    queryFn: () => fetchAttachments(itemId),
    enabled,
  }).data;
  const signature = attachments?.map((file) => `${file.id}:${file.screenMockup ? 1 : 0}`).join('|');
  const seen = useRef(signature);
  useEffect(() => {
    if (signature === undefined || seen.current === signature) return;
    seen.current = signature;
    void client.invalidateQueries({ queryKey: featureMockupsKey(projectId, itemKey) });
  }, [client, projectId, itemKey, signature]);
}
