import type { LinkCardsDto } from '@shiplean/core/api/linkCards';
import { featureTestIds as ids } from '../../testIds';
import { LinkGroup } from './LinkGroup';
import { MeetingLinkRow } from './MeetingLinkRow';
import { WorkItemLinkRow } from './WorkItemLinkRow';

// Linked meetings (newest first, D24), work item rows, then URL cards grouped Code and Pages. With Meetings off for the project the
// meeting group is hidden, header included (the server omits the rows too).
export function LinksList({
  cards,
  projectKey,
  projectId,
  itemKey,
  meetingsOn,
}: {
  cards: LinkCardsDto;
  projectKey: string;
  projectId: string;
  itemKey: string;
  meetingsOn: boolean;
}) {
  const meetings = meetingsOn
    ? cards.workItems
        .filter((row) => row.meeting)
        .sort((a, b) => (b.meeting?.startedAt ?? '').localeCompare(a.meeting?.startedAt ?? ''))
    : [];
  const workItems = cards.workItems.filter((row) => !row.meeting);
  return (
    <div className="grid grid-cols-[minmax(0,1fr)] gap-3">
      {meetings.length > 0 ? (
        <div className="grid grid-cols-[minmax(0,1fr)] gap-1">
          <h3
            data-testid={ids.linkMeetingsGroup}
            className="m-0 text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase"
          >
            Meetings
          </h3>
          <ul className="m-0 grid list-none grid-cols-[minmax(0,1fr)] rounded-control border border-edge bg-panel p-0">
            {meetings.map((row) => (
              <MeetingLinkRow key={row.id} row={row} projectKey={projectKey} />
            ))}
          </ul>
        </div>
      ) : null}
      {workItems.length > 0 ? (
        <div className="grid grid-cols-[minmax(0,1fr)] gap-1">
          <h3 className="m-0 text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
            Work items
          </h3>
          <ul className="m-0 grid list-none grid-cols-[minmax(0,1fr)] rounded-control border border-edge bg-panel p-0">
            {workItems.map((row) => (
              <WorkItemLinkRow key={row.id} row={row} projectKey={projectKey} />
            ))}
          </ul>
        </div>
      ) : null}
      <LinkGroup
        group="code"
        title="Code"
        cards={cards.code}
        projectId={projectId}
        itemKey={itemKey}
      />
      <LinkGroup
        group="page"
        title="Pages"
        cards={cards.pages}
        projectId={projectId}
        itemKey={itemKey}
      />
    </div>
  );
}
