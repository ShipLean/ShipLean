import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { isHtmlPage, type AttachmentDto } from '@shiplean/core/api/attachments';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { itemViewerImages } from '../../attachment/viewer/itemViewerImages';
import { limitsNote, listedGroups } from '../../feature/attachments/attachmentGroups';
import { CodePreview } from '../../feature/attachments/CodePreview';
import { isCodeFile } from '../../feature/attachments/codeFiles';
import { ImagePreview } from '../../feature/attachments/ImagePreview';
import { useMarkDesign } from '../../feature/attachments/useMarkDesign';
import { useMarkScreenMockup } from '../../feature/attachments/useMarkScreenMockup';
import { useChooseFilesIfPresent } from '../../feature/drop/dropZoneContext';
import { useDesignOn } from '../../feature/mockups/useDesignOn';
import { useDesignReviewOn } from '../../feature/mockups/useDesignReviewOn';
import { featureTestIds as ids } from '../../feature/testIds';
import { openImageViewer } from '../../../touch/imageViewer';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds } from '../testIds';
import { fetchAttachments, workItemAttachmentsKey } from '../workItemApi';
import { AttachmentGroups } from './AttachmentGroups';
import { AttachmentsHeading } from './AttachmentsHeading';
import { DesignMarksNote } from './DesignMarksNote';
import { useAttachmentEvents } from './useAttachmentEvents';
import { useAttachmentWrites } from './useAttachmentWrites';

// One attachment list for every work item. The heading, the groups, the design note and the gallery are the regions
// on screen. Design marks are the only Feature-only switch.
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
  const designSetting = useDesignOn(item.projectId);
  const reviewSetting = useDesignReviewOn({ id: item.projectId });
  const featureLevel = item.type.id === 'feature';
  const designOn = featureLevel && designSetting;
  const reviewOn = featureLevel && reviewSetting;
  const [previewing, setPreviewing] = useState<AttachmentDto | null>(null);
  const [coding, setCoding] = useState<AttachmentDto | null>(null);
  const list = attachments.data ?? [];
  const images = list.filter((attachment) => attachment.kind === 'image');
  const codeFiles = list.filter(
    (attachment) =>
      attachment.kind === 'file' &&
      !isHtmlPage(attachment.name, attachment.contentType) &&
      isCodeFile(attachment.name),
  );
  const { touch } = useTouchShell();
  const preview = (attachment: AttachmentDto) => {
    if (codeFiles.some((file) => file.id === attachment.id)) {
      setCoding(attachment);
      return;
    }
    if (!touch) return setPreviewing(attachment);
    const viewerImages = itemViewerImages(list);
    const start = viewerImages.findIndex((image) => image.src === attachment.downloadUrl);
    openImageViewer({ images: viewerImages, start: Math.max(start, 0), context: item.key });
  };
  const error = choose
    ? (writes.archive.error ?? mark.error ?? markDesign.error)
    : (writes.upload.error ?? writes.archive.error);
  const start = previewing ? images.findIndex((image) => image.id === previewing.id) : 0;
  const codeStart = coding ? codeFiles.findIndex((file) => file.id === coding.id) : 0;
  return (
    <div data-testid={ids.attachmentsRail}>
      <section
        data-testid={workItemTestIds.attachments}
        aria-label="Attachments"
        className="grid content-start gap-2"
      >
        <AttachmentsHeading
          count={list.length}
          attaching={!choose && writes.upload.isPending}
          onChoose={choose}
          onFiles={(files) => writes.upload.mutate(files)}
        />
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
          <AttachmentGroups
            groups={listedGroups(list, designOn, reviewOn)}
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
        )}
        {designOn && list.length > 0 ? <DesignMarksNote reviewOn={reviewOn} /> : null}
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
        {coding ? (
          <CodePreview
            key={coding.id}
            files={codeFiles}
            start={Math.max(codeStart, 0)}
            onClose={() => setCoding(null)}
          />
        ) : null}
      </section>
    </div>
  );
}
