import { useQuery } from '@tanstack/react-query';
import type { AttachmentVideoDto } from '@shiplean/core/api/attachments';
import { api } from '@shiplean/core/api/client';

export const attachmentVideoKey = (projectId: string, attachmentId: string) =>
  ['projects', projectId, 'attachments', attachmentId, 'video'] as const;

export const fetchAttachmentVideo = (attachmentId: string) =>
  api.get<AttachmentVideoDto>(`/api/attachments/${encodeURIComponent(attachmentId)}/video`);

/** A video attachment's page data; `enabled` is false until the Markdown read has said it is not Markdown. */
export const useAttachmentVideo = (projectId: string, attachmentId: string, enabled: boolean) =>
  useQuery({
    queryKey: attachmentVideoKey(projectId, attachmentId),
    queryFn: () => fetchAttachmentVideo(attachmentId),
    enabled,
  });

/** Counts one play (attachment.video_played); the page calls it once per load, on the first play. */
export const recordVideoPlay = (attachmentId: string) =>
  api.post<undefined>(`/api/attachments/${encodeURIComponent(attachmentId)}/plays`);
