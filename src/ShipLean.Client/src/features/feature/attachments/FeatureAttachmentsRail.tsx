import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { useProjectByKey } from '../../../realtime/useProjectByKey';
import { useAttachmentEvents } from '../../workItem/side/useAttachmentEvents';
import { useAttachmentWrites } from '../../workItem/side/useAttachmentWrites';
import { workItemTestIds } from '../../workItem/testIds';
import { fetchAttachments, workItemAttachmentsKey } from '../../workItem/workItemApi';
import { openImageViewer } from '../../../touch/imageViewer';
import { useTouchShell } from '../../../touch/useTouchShell';
import { itemViewerImages } from '../../attachment/viewer/itemViewerImages';
import { DesignMarkIcon } from '../../designReview/DesignMarkIcon';
import { useChooseFiles } from '../drop/dropZoneContext';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { useDesignOn } from '../mockups/useDesignOn';
import { useDesignReviewOn } from '../mockups/useDesignReviewOn';
import { featureTestIds as ids } from '../testIds';
import {
  attachmentGroups,
  designGroup,
  limitsNote,
  mockupGroup,
  ofDesigns,
  ofKind,
  ofKindUnmarked,
  ofMockups,
} from './attachmentGroups';
import { ImagePreview } from './ImagePreview';
import { useMarkDesign } from './useMarkDesign';
import { useMarkScreenMockup } from './useMarkScreenMockup';
import { RailGroup } from './RailGroup';

// The Feature's attachments grouped by what opening them does. Attaching saves at once and never touches the draft.
export function FeatureAttachmentsRail({ item, projectKey }: FeatureRegionProps) {
  const project = useProjectByKey(projectKey).data;
  const attachments = useQuery({
    queryKey: workItemAttachmentsKey(item.projectId, item.key),
    queryFn: () => fetchAttachments(item.id),
  });
  useAttachmentEvents(item.projectId, item.key, item.id);
  const writes = useAttachmentWrites(item.projectId, item.key, item.id);
  const mark = useMarkScreenMockup(item.projectId, item.key);
  const markDesign = useMarkDesign(item.projectId, item.key);
  const choose = useChooseFiles();
  const designOn = useDesignOn(item.projectId);
  const reviewOn = useDesignReviewOn({ id: item.projectId });
  const [previewing, setPreviewing] = useState<AttachmentDto | null>(null);
  const list = attachments.data ?? [];
  const { touch } = useTouchShell();
  // At touch a tapped image opens the full-screen viewer on the item's images; above that, the preview dialog.
  const preview = (attachment: AttachmentDto) => {
    if (!touch) return setPreviewing(attachment);
    const images = itemViewerImages(list);
    const start = images.findIndex((image) => image.src === attachment.downloadUrl);
    openImageViewer({ images, start: Math.max(start, 0), context: item.key });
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
  const error = writes.archive.error ?? mark.error ?? markDesign.error;
  return (
    <div data-testid={ids.attachmentsRail}>
      {project ? (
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
              data-testid={ids.railCount}
              className="text-[length:var(--text-xs)] text-ink-muted"
            >
              {list.length}
            </span>
            <button
              type="button"
              data-testid={ids.railAttach}
              className="ml-auto h-6 rounded-control px-2 touch:min-h-[var(--touch-target)] text-[length:var(--text-xs)] text-signal hover:bg-signal-soft"
              onClick={() => choose()}
            >
              + Attach
            </button>
          </div>
          {error ? (
            <p
              role="alert"
              data-testid={ids.railError}
              className="m-0 text-[length:var(--text-sm)] text-alert"
            >
              {error.message}
            </p>
          ) : null}
          {attachments.isError ? (
            <p role="alert" className="m-0 text-[length:var(--text-sm)] text-alert">
              The attachments could not be loaded.
            </p>
          ) : list.length === 0 && attachments.isSuccess ? (
            <span
              data-testid={ids.railEmpty}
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
                    writes.retryYouTube.isPending
                      ? (writes.retryYouTube.variables?.id ?? null)
                      : null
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
            <ImagePreview attachment={previewing} onClose={() => setPreviewing(null)} />
          ) : null}
        </section>
      ) : null}
    </div>
  );
}
