import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { AskHistoryLineDto } from '@shiplean/core/api/asks';
import type { RevisionDto } from '@shiplean/core/api/workItems';
import { AskHistoryLine } from '../../asks/AskHistoryLine';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';
import { fetchHistory, useWorkItem, workItemHistoryKey } from '../workItemApi';
import { RevisionItem } from './RevisionItem';

type RailEntry =
  | { kind: 'revision'; at: string; revision: RevisionDto }
  | { kind: 'ask'; at: string; line: AskHistoryLineDto };

const RECENT_ON_TOUCH = 3;

const TOUCH_HINT = `Every save is one revision, newest first. Velocity and burndown read State and Story points
        from this trail. Decisions and questions aren't fields, so they don't add a revision. Each
        one raised, answered, changed or withdrawn is still a line here, with its D or Q badge.`;

// A token project has no velocity and no story points to speak of.
const TOKEN_TOUCH_HINT = `Every save is one revision, newest first. Decisions and questions aren't fields, so they don't
        add a revision. Each one raised, answered, changed or withdrawn is still a line here, with its D or Q badge.`;

const DESKTOP_HINT =
  "Decisions and questions aren't fields, so they don't add a revision. Each one raised, answered, changed or withdrawn is still a line here, with its D or Q badge.";

// Both lists come newest first with server UTC ISO times, so the strings compare as times. A revision wins a tie.
function interleave(revisions: RevisionDto[], asks: AskHistoryLineDto[]): RailEntry[] {
  const entries: RailEntry[] = [
    ...revisions.map((revision): RailEntry => ({
      kind: 'revision',
      at: revision.changedAt,
      revision,
    })),
    ...asks.map((line): RailEntry => ({ kind: 'ask', at: line.at, line })),
  ];
  return entries
    .map((entry, index) => ({ entry, index }))
    .sort((a, b) =>
      a.entry.at === b.entry.at ? a.index - b.index : a.entry.at < b.entry.at ? 1 : -1,
    )
    .map(({ entry }) => entry);
}

// The item's field changes, newest first. The key sits under the item's, so the item's live refetch and Save reach it.
export function HistorySection({
  project,
  itemKey,
  hint,
}: {
  project: ProjectDto;
  itemKey: string;
  // The line under the title; a work item's by default. A meeting says its own, since it has no State or points.
  hint?: string;
}) {
  const item = useWorkItem(project.id, itemKey).data;
  const history = useQuery({
    queryKey: workItemHistoryKey(project.id, itemKey),
    queryFn: () => fetchHistory(item?.id ?? ''),
    enabled: item !== undefined,
  });
  const { touch } = useTouchShell();
  const [showAll, setShowAll] = useState(false);
  if (!item) return null;
  const revisions = history.data?.revisions ?? [];
  const rail = interleave(revisions, history.data?.asks ?? []);
  // On a phone the newest three entries show, then one control for the rest (SHIP-714 D7).
  const truncated = touch && !showAll && rail.length > RECENT_ON_TOUCH;
  const shown = truncated ? rail.slice(0, RECENT_ON_TOUCH) : rail;
  // On a desktop the list comes straight after the title, with the short note about the badges under it (SHIP-2548 D7);
  // the touch layout keeps the longer hint above the list.
  const hintLine = touch ? (
    <p data-testid={ids.historyHint} className="m-0 text-[length:var(--text-xs)] text-ink-muted">
      {hint ?? (item.tokens ? TOKEN_TOUCH_HINT : TOUCH_HINT)}
    </p>
  ) : (
    <p
      data-testid={ids.historyHint}
      className="-mt-1 mb-0 text-[length:var(--text-xs)] text-ink-muted"
    >
      {hint ?? DESKTOP_HINT}
    </p>
  );
  return (
    <section
      data-testid={ids.history}
      aria-label="History"
      className="grid grid-cols-[minmax(0,1fr)] content-start gap-2"
    >
      <div className="flex items-center gap-2">
        <span className="text-[length:var(--text-xs)] font-semibold tracking-wide text-ink-muted uppercase">
          History
        </span>
        <span
          data-testid={ids.historyCount}
          className="text-[length:var(--text-xs)] text-ink-muted"
        >
          {revisions.length} revisions
        </span>
      </div>
      {touch ? hintLine : null}
      {history.isError ? (
        <p
          data-testid={ids.historyLoadFailed}
          role="alert"
          className="m-0 text-[length:var(--text-sm)] text-alert"
        >
          The history could not be loaded.
        </p>
      ) : (
        <ol className="m-0 grid grid-cols-[minmax(0,1fr)] list-none p-0">
          {shown.map((entry) =>
            entry.kind === 'revision' ? (
              <RevisionItem key={`rev-${entry.revision.rev}`} revision={entry.revision} />
            ) : (
              <AskHistoryLine
                key={`${entry.line.badge}-${entry.line.kind}-${entry.line.at}`}
                line={entry.line}
              />
            ),
          )}
        </ol>
      )}
      {touch ? null : hintLine}
      {truncated ? (
        <button
          type="button"
          data-testid={ids.historyShowAll}
          className="h-[var(--touch-target)] w-full rounded-control border border-dashed border-edge text-[length:var(--text-sm)] text-signal"
          onClick={() => setShowAll(true)}
        >
          Show all {rail.length} {rail.length === revisions.length ? 'revisions' : 'entries'}
        </button>
      ) : null}
    </section>
  );
}
