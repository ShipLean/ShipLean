import { useProjectByKey } from '../../../realtime/useProjectByKey';
import { AttachmentsList } from '../../workItem/side/AttachmentsList';
import type { FeatureRegionProps } from '../FeatureRegionProps';

// The Feature page's attachment list. The list itself is shared with every work item; this waits for the project the
// Feature page loads on its own, then shows it. Design marks turn on inside the list because the item is a Feature.
export function FeatureAttachmentsRail({ item, projectKey }: FeatureRegionProps) {
  const project = useProjectByKey(projectKey).data;
  if (!project) return null;
  return <AttachmentsList item={item} projectKey={projectKey} />;
}
