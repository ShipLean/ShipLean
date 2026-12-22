import type { ProjectDto } from '@shiplean/core/api/projects';
import { useWorkItem } from '../workItemApi';
import { AttachmentsList } from './AttachmentsList';

// The item's attachments. The same list a Feature uses; design marks stay off because this item is not a Feature.
export function AttachmentsSection({ project, itemKey }: { project: ProjectDto; itemKey: string }) {
  const item = useWorkItem(project.id, itemKey).data;
  if (!item) return null;
  return <AttachmentsList item={item} projectKey={project.key} />;
}
