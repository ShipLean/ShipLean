import { sendForm } from '@shiplean/core/api/client';
import type { AttachmentDto } from '@shiplean/core/api/attachments';

/** Attaches one file as multipart form data. `screenMockup` is sent only when given; left out, the server keeps the mark. */
export function uploadAttachment(
  workItemId: string,
  file: File,
  options?: { screenMockup?: boolean },
): Promise<AttachmentDto> {
  const form = new FormData();
  form.append('file', file, file.name);
  const query =
    options?.screenMockup === undefined ? '' : `?screenMockup=${String(options.screenMockup)}`;
  return sendForm<AttachmentDto>(
    'POST',
    `/api/work-items/${encodeURIComponent(workItemId)}/attachments${query}`,
    form,
    'That file is too large to attach.',
  );
}
