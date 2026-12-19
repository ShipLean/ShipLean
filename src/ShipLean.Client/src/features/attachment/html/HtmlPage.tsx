import { ApiRequestError } from '@shiplean/core/api/client';
import type { AttachmentSlotProps } from '../../../slots/AttachmentSlot';
import { MockupFrameView } from '../../design/viewer/MockupFrameView';
import { AttachmentUnavailable } from '../AttachmentUnavailable';
import { attachmentTestIds as ids } from '../testIds';
import { HtmlHeader } from './HtmlHeader';
import { useAttachmentFrame } from './htmlPageApi';

// What the attachment page said for a file that is neither Markdown, a video nor an HTML page, before those had a page.
const notMarkdownMessage = 'That attachment is not a Markdown file.';

// One HTML attachment's page: the header, then the page rendered in Design's sandboxed mock-up frame, which can't reach
// the app. Download stays in the header.
export function HtmlPage({ project, itemKey, attachmentId }: AttachmentSlotProps) {
  const query = useAttachmentFrame(project.id, attachmentId);
  const data = query.data;
  if (data) {
    return (
      <div data-testid={ids.htmlScreen} className="flex min-h-0 flex-1 flex-col">
        <HtmlHeader projectKey={project.key} itemKey={itemKey} data={data} />
        <MockupFrameView baseUrl={data.frame.baseUrl} name={data.attachment.name} />
      </div>
    );
  }
  if (query.error) {
    const error = query.error;
    const notFound = error instanceof ApiRequestError && error.code === 'not_found';
    const notHtml = error instanceof ApiRequestError && error.code === 'not_html';
    return (
      <AttachmentUnavailable
        kind={notFound ? 'notFound' : 'loadFailed'}
        message={notHtml ? notMarkdownMessage : error.message}
        projectKey={project.key}
        itemKey={itemKey}
      />
    );
  }
  return null;
}
