import { useState } from 'react';
import { ApiRequestError } from '@shiplean/core/api/client';
import type { AttachmentSlotProps } from '../../slots/AttachmentSlot';
import { useAttachmentMarkdown } from '../feature/featureApi';
import { AttachmentUnavailable } from './AttachmentUnavailable';
import { useItemAttachment } from './useItemAttachment';
import { AttachmentBody } from './body/AttachmentBody';
import { AttachmentEditor } from './body/AttachmentEditor';
import { routePath } from '../../routes';
import { useTopBar } from '../../touch/TopBar';
import { useTouchShell } from '../../touch/useTouchShell';
import { AttachmentHeader } from './header/AttachmentHeader';
import type { AttachmentView } from './header/ViewToggle';
import { useReplaceAttachment } from './header/useReplaceAttachment';
import { VideoAttachmentScreen } from './video/VideoAttachmentScreen';
import { AttachmentSidePanel } from './side/AttachmentSidePanel';
import { attachmentTestIds as ids } from './testIds';
import { AttachmentTouchHeader } from './touch/AttachmentTouchHeader';
import { ContentsPill } from './touch/ContentsPill';

// One Markdown attachment on its own page (attachment.html): header and toolbar, the body rendered, as source or in the
// editor, and the side panel. One request fills it; a teammate's change reads it again, and a replace or a save moves
// to the new copy. The draft outlives switching views; Cancel or Save drops it.
export function AttachmentScreen({ project, itemKey, attachmentId }: AttachmentSlotProps) {
  const { touch } = useTouchShell();
  // The phone's header is a different layout, not a squeezed desktop one.
  const Header = touch ? AttachmentTouchHeader : AttachmentHeader;
  // ‹ back to the item is in the top bar on a phone (C13); the in-page ← goes.
  useTopBar(
    touch
      ? { back: { to: routePath('workItem', { key: project.key, itemKey }), label: itemKey } }
      : {},
  );
  const [view, setView] = useState<AttachmentView>('rendered');
  const [draft, setDraft] = useState<string | null>(null);
  const query = useAttachmentMarkdown(project.id, attachmentId);
  const data = query.data;
  const upload = useReplaceAttachment(
    project.id,
    project.key,
    itemKey,
    attachmentId,
    data?.workItem.id ?? '',
  );
  const tooLarge =
    query.error instanceof ApiRequestError && query.error.code === 'markdown_too_large';
  const tooLargeFile = useItemAttachment(project.id, itemKey, attachmentId, tooLarge);
  const saving = upload.isPending && upload.variables.savedText === true;
  const uploadError = upload.error?.message ?? null;
  const savedText = upload.variables?.savedText === true;

  let content;
  if (data) {
    content = (
      <>
        <Header
          projectKey={project.key}
          itemKey={itemKey}
          data={data}
          view={view}
          onViewChange={setView}
          replacing={upload.isPending}
          replaceError={savedText ? null : uploadError}
          onReplace={(file) => upload.mutate({ file, currentName: data.attachment.name })}
        />
        <div className="grid min-h-0 flex-1 grid-cols-[minmax(0,1fr)_17rem] overflow-auto touch:grid-cols-1 touch:overflow-visible">
          {view === 'edit' ? (
            <AttachmentEditor
              projectId={project.id}
              workItemId={data.workItem.id}
              itemKey={itemKey}
              name={data.attachment.name}
              value={draft ?? data.markdown}
              changed={draft !== null && draft !== data.markdown}
              saving={saving}
              error={savedText ? uploadError : null}
              onChange={setDraft}
              onSave={() => {
                const file = new File([draft ?? data.markdown], data.attachment.name, {
                  type: 'text/markdown',
                });
                upload.mutate(
                  { file, currentName: data.attachment.name, savedText: true },
                  {
                    onSuccess: () => {
                      setDraft(null);
                      setView('rendered');
                    },
                  },
                );
              }}
              onCancel={() => {
                setDraft(null);
                setView('rendered');
              }}
            />
          ) : (
            <AttachmentBody data={data} view={view} />
          )}
          {touch ? null : (
            <AttachmentSidePanel projectKey={project.key} itemKey={itemKey} data={data} />
          )}
        </div>
        {touch && view === 'rendered' ? <ContentsPill outline={data.outline} /> : null}
      </>
    );
  } else if (query.error instanceof ApiRequestError && query.error.code === 'not_markdown') {
    content = (
      <VideoAttachmentScreen project={project} itemKey={itemKey} attachmentId={attachmentId} />
    );
  } else if (query.error) {
    const error = query.error;
    const notFound = error instanceof ApiRequestError && error.code === 'not_found';
    content = (
      <AttachmentUnavailable
        kind={notFound ? 'notFound' : 'loadFailed'}
        message={error.message}
        projectKey={project.key}
        itemKey={itemKey}
        downloadUrl={
          tooLarge ? `/api/attachments/${encodeURIComponent(attachmentId)}/content` : undefined
        }
        file={tooLargeFile}
      />
    );
  } else {
    content = null;
  }

  return (
    <section
      data-testid={ids.screen}
      aria-label="Attachment"
      className="flex min-h-0 flex-1 flex-col touch:block"
    >
      {content}
    </section>
  );
}
