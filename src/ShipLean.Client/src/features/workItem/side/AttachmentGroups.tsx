import type { AttachmentDto } from '@shiplean/core/api/attachments';
import type { ListedGroup } from '../../feature/attachments/attachmentGroups';
import { RailGroup } from '../../feature/attachments/RailGroup';

// The bordered stack of groups: screen mock-ups, designs to review, then markdown, video, image and file.
export function AttachmentGroups({
  groups,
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
  groups: ListedGroup[];
  projectKey: string;
  itemKey: string;
  onPreview: (attachment: AttachmentDto) => void;
  onRemove: (attachment: AttachmentDto) => void;
  designOn: boolean;
  reviewOn: boolean;
  markingId: string | null;
  markingDesignId: string | null;
  onToggleMockup: (attachment: AttachmentDto) => void;
  onToggleDesign: (attachment: AttachmentDto) => void;
  retryingYouTube: string | null;
  onRetryYouTube: (attachment: AttachmentDto) => void;
}) {
  return (
    <div className="grid overflow-hidden rounded-md border border-edge bg-panel">
      {groups.map((group) => (
        <RailGroup
          key={group.kind}
          kind={group.kind}
          title={group.title}
          hint={group.hint}
          attachments={group.attachments}
          projectKey={projectKey}
          itemKey={itemKey}
          onPreview={onPreview}
          onRemove={onRemove}
          designOn={designOn}
          reviewOn={reviewOn}
          markingId={markingId}
          markingDesignId={markingDesignId}
          onToggleMockup={onToggleMockup}
          onToggleDesign={onToggleDesign}
          retryingYouTube={retryingYouTube}
          onRetryYouTube={onRetryYouTube}
        />
      ))}
    </div>
  );
}
