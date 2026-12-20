import { sendForm } from '@shiplean/core/api/client';
import type { AttachmentDto } from '@shiplean/core/api/attachments';

/** Attaches one file as multipart form data. `screenMockup` and `design` are sent only when given; left out, the server keeps the mark. */
export function uploadAttachment(
  workItemId: string,
  file: File,
  options?: { screenMockup?: boolean; design?: boolean },
): Promise<AttachmentDto> {
  const form = new FormData();
  form.append('file', file, file.name);
  const params = new URLSearchParams();
  if (options?.screenMockup !== undefined) params.set('screenMockup', String(options.screenMockup));
  if (options?.design !== undefined) params.set('design', String(options.design));
  const query = params.size === 0 ? '' : `?${params.toString()}`;
  return sendForm<AttachmentDto>(
    'POST',
    `/api/work-items/${encodeURIComponent(workItemId)}/attachments${query}`,
    form,
    'That file is too large to attach.',
  );
}
