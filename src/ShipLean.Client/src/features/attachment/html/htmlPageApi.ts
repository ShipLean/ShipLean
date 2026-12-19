import { useQuery } from '@tanstack/react-query';
import type { AttachmentFrameDto } from '@shiplean/core/api/attachments';
import { api } from '@shiplean/core/api/client';

const attachmentFrameKey = (projectId: string, attachmentId: string) =>
  ['projects', projectId, 'attachments', attachmentId, 'frame'] as const;

export const createAttachmentFrame = (attachmentId: string) =>
  api.post<AttachmentFrameDto>(`/api/attachments/${encodeURIComponent(attachmentId)}/frame`);

/**
 * An HTML attachment's page data with a fresh frame token, as Design's useMockupFrame: nothing is kept after the page
 * closes (gcTime 0) and nothing refetches while it is open.
 */
export const useAttachmentFrame = (projectId: string, attachmentId: string) =>
  useQuery({
    queryKey: attachmentFrameKey(projectId, attachmentId),
    queryFn: () => createAttachmentFrame(attachmentId),
    gcTime: 0,
    staleTime: Infinity,
    refetchOnWindowFocus: false,
    retry: false,
  });
