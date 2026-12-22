import { useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { useChooseFilesIfPresent } from '../../feature/drop/dropZoneContext';
import {
  attachmentGroups,
  designGroup,
  limitsNote,
  mockupGroup,
  ofDesigns,
  ofKind,
  ofKindUnmarked,
  ofMockups,
} from '../../feature/attachments/attachmentGroups';
import { ImagePreview } from '../../feature/attachments/ImagePreview';
import { RailGroup } from '../../feature/attachments/RailGroup';
import { useMarkDesign } from '../../feature/attachments/useMarkDesign';
import { useMarkScreenMockup } from '../../feature/attachments/useMarkScreenMockup';
import { featureTestIds as ids } from '../../feature/testIds';
import { useDesignOn } from '../../feature/mockups/useDesignOn';
import { useDesignReviewOn } from '../../feature/mockups/useDesignReviewOn';
import { DesignMarkIcon } from '../../designReview/DesignMarkIcon';
import { itemViewerImages } from '../../attachment/viewer/itemViewerImages';
import { openImageViewer } from '../../../touch/imageViewer';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds } from '../testIds';
import { fetchAttachments, workItemAttachmentsKey } from '../workItemApi';
import { useAttachmentEvents } from './useAttachmentEvents';
import { useAttachmentWrites } from './useAttachmentWrites';

// One attachment list for every work item. Design marks (screen mock-ups, designs to review) are a Feature-only
// switch on this same list; every other type gets the groups, the gallery and the file actions without them.
export function AttachmentsList({ item, projectKey }: { item: WorkItemDto; projectKey: string }) {
  const attachments = useQuery({
    queryKey: workItemAttachmentsKey(item.projectId, item.key),
    queryFn: () => fetchAttachments(item.id),
  });
  useAttachmentEvents(item.projectId, item.key, item.id);
  const writes = useAttachmentWrites(item.projectId, item.key, item.id);
  const mark = useMarkScreenMockup(item.projectId, item.key);
  const markDesign = useMarkDesign(item.projectId, item.key);
  const choose = useChooseFilesIfPresent();
  const picker = useRef<HTMLInputElement>(null);
  const designSetting = useDesignOn(item.projectId);
  const reviewSetting = useDesignReviewOn({ id: item.projectId });
  const featureLevel = item.type.id === 'feature';
  const designOn = featureLevel && designSetting;
  const reviewOn = featureLevel && reviewSetting;
  const [previewing, setPreviewing] = useState<AttachmentDto | null>(null);
  const list = attachments.data ?? [];
  const images = list.filter((attachment) => attachment.kind === 'image');
  const { touch } = useTouchShell();
  // At touch a tapped image opens the full-screen viewer on the item's images; above that, the preview dialog.
  const preview = (attachment: AttachmentDto) => {
    if (!touch) return setPreviewing(attachment);
    const viewerImages = itemViewerImages(list);
    const start = viewerImages.findIndex((image) => image.src === attachment.downloadUrl);
    openImageViewer({ images: viewerImages, start: Math.max(start, 0), context: item.key });
  };
  // With Design on, marked files lead in their own group; off, the groups are exactly the kinds.
  // A page marked both as a screen mock-up and as a design is listed once, under Designs to review (D19).
  const marked = designOn ? ofMockups(list).filter((a) => !(reviewOn && a.design)) : [];
  const designs = reviewOn ? ofDesigns(list) : [];
  const groups = [
    ...(marked.length === 0
      ? []
      : [
          {
            kind: 'mockup' as const,
            title: mockupGroup.title,
            hint: mockupGroup.hint(marked.length),
            attachments: marked,
          },
        ]),
    ...(designs.length === 0
      ? []
      : [
          {
            kind: 'design' as const,
            title: designGroup.title,
            hint: designGroup.hint(designs.length),
            attachments: designs,
          },
        ]),
    ...attachmentGroups.map(({ kind, title, hint }) => ({
      kind,
      title,
      hint,
      attachments: (designOn ? ofKindUnmarked(list, kind) : ofKind(list, kind)).filter(
        (attachment) => !(reviewOn && attachment.design),
      ),
    })),
  ].filter((group) => group.attachments.length > 0);
  const error = choose
    ? (writes.archive.error ?? mark.error ?? markDesign.error)
    : (writes.upload.error ?? writes.archive.error);
  const start = previewing ? images.findIndex((image) => image.id === previewing.id) : 0;
  return (
    <div data-testid={ids.attachmentsRail}>
      <section
        data-testid={workItemTestIds.attachments}
        aria-label="Attachments"
        className="grid content-start gap-2"
      >
        <div className="flex items-center gap-2">
          <span className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
            Attachments
          </span>
          <span
            data-testid={workItemTestIds.attachmentsCount}
            className="text-[length:var(--text-xs)] text-ink-muted"
          >
            {list.length}
          </span>
          <button
            type="button"
            data-testid={choose ? ids.railAttach : workItemTestIds.attachmentUpload}
            disabled={!choose && writes.upload.isPending}
            className="ml-auto h-6 rounded-control px-2 text-[length:var(--text-xs)] text-signal hover:bg-signal-soft disabled:opacity-50 touch:min-h-[var(--touch-target)]"
            onClick={() => (choose ? choose() : picker.current?.click())}
          >
            {!choose && writes.upload.isPending ? 'Attaching…' : '+ Attach'}
          </button>
          {choose ? null : (
            <input
              ref={picker}
              data-testid={workItemTestIds.attachmentFile}
              type="file"
              multiple
              aria-label="Attach files"
              className="hidden"
              onChange={(event) => {
                const files = Array.from(event.target.files ?? []);
                event.target.value = '';
                if (files.length > 0) writes.upload.mutate(files);
              }}
            />
          )}
        </div>
        {error ? (
          <p
            role="alert"
            data-testid={choose ? ids.railError : workItemTestIds.attachmentError}
            className="m-0 text-[length:var(--text-sm)] text-alert"
          >
            {error.message}
          </p>
        ) : null}
        {attachments.isError ? (
          <p
            role="alert"
            data-testid={workItemTestIds.attachmentsLoadFailed}
            className="m-0 text-[length:var(--text-sm)] text-alert"
          >
            The attachments could not be loaded.
          </p>
        ) : list.length === 0 && attachments.isSuccess ? (
          <span
            data-testid={workItemTestIds.attachmentsEmpty}
            className="text-[length:var(--text-sm)] text-ink-muted"
          >
            No attachments.
          </span>
        ) : (
          <div className="grid overflow-hidden rounded-md border border-edge bg-panel">
            {groups.map(({ kind, title, hint, attachments: inGroup }) => (
              <RailGroup
                key={kind}
                kind={kind}
                title={title}
                hint={hint}
                attachments={inGroup}
                projectKey={projectKey}
                itemKey={item.key}
                onPreview={preview}
                onRemove={(attachment) => writes.archive.mutate(attachment)}
                designOn={designOn}
                reviewOn={reviewOn}
                markingId={mark.isPending ? (mark.variables?.id ?? null) : null}
                markingDesignId={markDesign.isPending ? (markDesign.variables?.id ?? null) : null}
                onToggleMockup={(attachment) => mark.mutate(attachment)}
                onToggleDesign={(attachment) => markDesign.mutate(attachment)}
                retryingYouTube={
                  writes.retryYouTube.isPending ? (writes.retryYouTube.variables?.id ?? null) : null
                }
                onRetryYouTube={(attachment) => writes.retryYouTube.mutate(attachment)}
              />
            ))}
          </div>
        )}
        {designOn && list.length > 0 ? (
          <p
            data-testid={ids.railMockupHint}
            className="m-0 text-[length:var(--text-sm)] text-ink-muted"
          >
            ▣ marks a picture or page as a screen mock-up. Press it to switch the mark on or off.
            {reviewOn ? (
              <>
                {' '}
                <DesignMarkIcon /> does the same for a design to review, on HTML pages. A page can
                use any file on this Feature by name.
              </>
            ) : (
              ' A page can use any file on this Feature by name.'
            )}
          </p>
        ) : null}
        <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">
          Same name again replaces the file; the old copy is soft-deleted. {limitsNote}
        </p>
        {previewing ? (
          <ImagePreview
            key={previewing.id}
            images={images}
            start={Math.max(start, 0)}
            onClose={() => setPreviewing(null)}
          />
        ) : null}
      </section>
    </div>
  );
}
