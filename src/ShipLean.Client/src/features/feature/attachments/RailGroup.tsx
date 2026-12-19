import { useState } from 'react';
import type { AttachmentDto, AttachmentKind } from '@shiplean/core/api/attachments';
import { featureTestIds as ids } from '../testIds';
import { RailItem } from './RailItem';

const groupIds = {
  markdown: ids.railGroupMarkdown,
  video: ids.railGroupVideo,
  image: ids.railGroupImage,
  file: ids.railGroupFile,
} as const;

const mockupVisible = 4;

export type RailGroupKind = AttachmentKind | 'mockup' | 'design';

const groupTestId = (kind: RailGroupKind) =>
  kind === 'mockup'
    ? ids.railGroupMockup
    : kind === 'design'
      ? ids.railGroupDesign
      : groupIds[kind];

export function RailGroup({
  kind,
  title,
  hint,
  attachments,
  projectKey,
  itemKey,
  onPreview,
  onRemove,
  designOn,
  reviewOn,
  markingId,
  markingDesignId,
  onToggleMockup,
  onToggleDesign,
  retryingYouTube,
  onRetryYouTube,
}: {
  kind: RailGroupKind;
  title: string;
  hint: string;
  attachments: AttachmentDto[];
  projectKey: string;
  itemKey: string;
  onPreview: (attachment: AttachmentDto) => void;
  onRemove: (attachment: AttachmentDto) => void;
  designOn: boolean;
  reviewOn: boolean;
  /** The attachment whose screen mock-up mark is being saved, if any. */
  markingId: string | null;
  /** The attachment whose design mark is being saved, if any. */
  markingDesignId: string | null;
  onToggleMockup: (attachment: AttachmentDto) => void;
  onToggleDesign: (attachment: AttachmentDto) => void;
  /** The attachment whose YouTube retry is in flight, if any. */
  retryingYouTube: string | null;
  onRetryYouTube: (attachment: AttachmentDto) => void;
}) {
  const [expanded, setExpanded] = useState(false);
  const shown = kind === 'mockup' && !expanded ? attachments.slice(0, mockupVisible) : attachments;
  const hidden = attachments.length - shown.length;
  return (
    <div data-testid={groupTestId(kind)} data-kind={kind} className="grid">
      <div className="flex items-center justify-between px-2 pt-2 pb-1 text-[length:var(--text-xs)] text-ink-muted">
        <span className="font-semibold tracking-wide uppercase">{title}</span>
        <span>{hint}</span>
      </div>
      <ul className="m-0 grid list-none p-0">
        {shown.map((attachment) => (
          <RailItem
            key={attachment.id}
            attachment={attachment}
            projectKey={projectKey}
            itemKey={itemKey}
            onPreview={onPreview}
            onRemove={onRemove}
            designOn={designOn}
            reviewOn={reviewOn}
            inDesignGroup={kind === 'design'}
            markingMockup={markingId === attachment.id}
            markingDesign={markingDesignId === attachment.id}
            onToggleMockup={onToggleMockup}
            onToggleDesign={onToggleDesign}
            retryingYouTube={retryingYouTube === attachment.id}
            onRetryYouTube={() => onRetryYouTube(attachment)}
          />
        ))}
      </ul>
      {hidden > 0 && (
        <button
          type="button"
          data-testid={ids.railMockupMore}
          className="h-6 touch:min-h-10 px-2 text-left text-[length:var(--text-xs)] text-signal hover:bg-signal-soft"
          onClick={() => setExpanded(true)}
        >
          {hidden} more
        </button>
      )}
    </div>
  );
}
