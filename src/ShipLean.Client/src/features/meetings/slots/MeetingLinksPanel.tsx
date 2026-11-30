import type { FunctionComponent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { WorkItemChanges, WorkItemDto } from '@shiplean/core/api/workItems';
import { DraftContext } from '../../workItem/form/DraftContext';
import { draftOf, linkChangesOf, type DraftLink } from '../../workItem/form/draft';
import { LinksEditor } from '../../workItem/links/LinksEditor';
import { fetchWorkItem, patchWorkItem, useWorkItem, workItemKey } from '../../workItem/workItemApi';
import { meetingsLinksTestIds } from '../linksTestIds';
import { meetingsTestIds } from '../testIds';

export interface MeetingLinksPanelProps {
  project: ProjectDto;
  meetingKey: string;
  // The add-link picker's open state, owned by the page so the unlinked banner can open it (see useAddLinkOpen).
  addOpen?: boolean;
  onAddOpenChange?: (open: boolean) => void;
}

const NO_CHANGES: WorkItemChanges = {
  title: null,
  description: null,
  acceptanceCriteria: null,
  reproSteps: null,
  severity: null,
  state: null,
  assignee: null,
  sprint: null,
  priority: null,
  points: null,
  parent: null,
  tags: null,
  addLinks: [],
  removeLinkIds: [],
};

// The meeting's links: the work item Links editor, bound to the meeting's key. A meeting has no form and no Save, so the
// editor's draft is the saved links, and each change it makes is written at once through the work item PATCH (the same
// write path the work item form uses), then the item is read again. A refused write shows its message under the editor.
export const MeetingLinksPanel: FunctionComponent<MeetingLinksPanelProps> = ({
  project,
  meetingKey,
  addOpen,
  onAddOpenChange,
}) => {
  const item = useWorkItem(project.id, meetingKey).data;
  return (
    <div data-testid={meetingsTestIds.slotMeetingLinksPanel}>
      {item ? (
        <SavedLinks
          project={project}
          meetingKey={meetingKey}
          item={item}
          addOpen={addOpen}
          onAddOpenChange={onAddOpenChange}
        />
      ) : null}
    </div>
  );
};

function SavedLinks({
  project,
  meetingKey,
  item,
  addOpen,
  onAddOpenChange,
}: MeetingLinksPanelProps & { item: WorkItemDto }) {
  const queryClient = useQueryClient();
  const base = draftOf(item);
  const write = useMutation({
    mutationFn: (links: DraftLink[]) => {
      const { add, removeIds } = linkChangesOf(base, { ...base, links });
      return patchWorkItem(item.id, {
        expectedRevision: item.revision,
        changes: { ...NO_CHANGES, addLinks: add, removeLinkIds: removeIds },
      });
    },
    onSettled: async () => {
      await queryClient.fetchQuery({
        queryKey: workItemKey(project.id, meetingKey),
        queryFn: () => fetchWorkItem(project.id, meetingKey),
        staleTime: 0,
      });
      // The meeting's own read and the lists carry link counts.
      await queryClient.invalidateQueries({ queryKey: ['meetings', meetingKey] });
      await queryClient.invalidateQueries({ queryKey: ['projects', project.id, 'meetings'] });
    },
  });
  return (
    <DraftContext.Provider
      value={{ links: base.links, changed: false, setLinks: (links) => write.mutate(links) }}
    >
      <LinksEditor
        project={project}
        itemKey={meetingKey}
        addOpen={addOpen}
        onAddOpenChange={onAddOpenChange}
      />
      {write.error ? (
        <p
          role="alert"
          data-testid={meetingsLinksTestIds.linksSaveError}
          className="text-[length:var(--text-xs)] text-alert"
        >
          {write.error.message}
        </p>
      ) : null}
    </DraftContext.Provider>
  );
}
