import { useMemo } from 'react';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { workItemTestIds as ids } from '../testIds';
import { workItemAttachmentsKey } from '../workItemApi';
import { MarkdownSection } from './MarkdownSection';

export function DescriptionSection({
  item,
  value,
  changed,
  onChange,
}: {
  item: WorkItemDto;
  value: string;
  changed: boolean;
  onChange: (description: string) => void;
}) {
  const projectKey = item.key.split('-')[0] ?? '';
  // Stories and tasks only. The editor keeps the markdown; View links keys of this project.
  const ticketLinks = useMemo(
    () =>
      item.type.id === 'story' || item.type.id === 'task'
        ? { projectKey, itemKey: item.key, projectId: item.projectId }
        : undefined,
    [item.type.id, item.key, item.projectId, projectKey],
  );
  return (
    <MarkdownSection
      title="Description"
      field="description"
      emptyText="No description yet. Edit to add one."
      value={value}
      savedValue={item.description}
      savedHtml={item.descriptionHtml}
      changed={changed}
      workItemId={item.id}
      attachmentsKey={workItemAttachmentsKey(item.projectId, item.key)}
      ticketLinks={ticketLinks}
      ids={{
        section: ids.description,
        view: ids.descriptionView,
        edit: ids.descriptionEdit,
        input: ids.descriptionInput,
        preview: ids.descriptionPreview,
        pasting: ids.descriptionPasting,
        pasteError: ids.descriptionPasteError,
        externalNote: ids.descriptionExternalNote,
      }}
      onChange={onChange}
    />
  );
}
