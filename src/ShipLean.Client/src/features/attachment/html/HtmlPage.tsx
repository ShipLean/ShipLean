import { ApiRequestError } from '@shiplean/core/api/client';
import { Navigate } from 'react-router-dom';
import type { AttachmentSlotProps } from '../../../slots/AttachmentSlot';
import { routePath } from '../../../routes';
import { MockupFrameView } from '../../design/viewer/MockupFrameView';
import { useDesignReviewOn } from '../../feature/mockups/useDesignReviewOn';
import { AttachmentUnavailable } from '../AttachmentUnavailable';
import { attachmentTestIds as ids } from '../testIds';
import { HtmlHeader } from './HtmlHeader';
import { useAttachmentFrame } from './htmlPageApi';

// What the attachment page said for a file that is neither Markdown, a video nor an HTML page, before those had a page.
const notMarkdownMessage = 'That attachment is not a Markdown file.';

// One HTML attachment's page: the header, then the page rendered in Design's sandboxed mock-up frame, which can't reach
// the app. Download stays in the header. A design to review opens its review page instead, so every link to the file leads
// to the comments and answers.
export function HtmlPage({ project, itemKey, attachmentId }: AttachmentSlotProps) {
  const reviewOn = useDesignReviewOn({ id: project.id });
  const query = useAttachmentFrame(project.id, attachmentId);
  const data = query.data;
  if (data && reviewOn && data.attachment.design) {
    return (
      <Navigate
        replace
        to={routePath(
          'designMockup',
          { key: project.key, itemKey: data.workItem.key },
          { file: data.attachment.name },
        )}
      />
    );
  }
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
