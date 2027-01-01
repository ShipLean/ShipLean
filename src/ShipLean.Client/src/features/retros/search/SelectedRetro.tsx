import { Link } from 'react-router-dom';
import { routePath } from '../../../routes';
import { ItemLink } from '../../itemPeek/ItemLink';
import { retroSharedTestIds as shared } from '../../retroShared/testIds';
import { RetroBoard } from '../../retroShared/board/RetroBoard';
import { CompiledFrom } from './parts/CompiledFrom';
import { SelectedHeader } from './parts/SelectedHeader';
import { FailureLog } from '../sprint/views/byWorkItem/FailureLog';
import { cardAddTarget, cardColumns } from '../sprint/views/byWorkItem/cardColumns';
import { retrosTestIds as ids } from '../testIds';
import { highlightedRow } from './parts/matches';
import { OpenRetroView } from './touch/OpenRetroView';
import { useTouchShell } from '../../../touch/useTouchShell';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import type { RetroActionScope } from '../../retroShared/actionDialog/RetroActionScope';
import type { AddTarget } from '../../retroShared/board/AddTarget';
import type { RetroCardDto } from '@shiplean/core/api/retros';
import type { RetrosSearchSlotProps } from './SearchSlotProps';

/** The whole retro of the selected point as a board of the same notes and buttons as everywhere else, the clicked point highlighted, and the raw log open when that point matched only there. */
export function SelectedRetro({ project, query, search, pointId }: RetrosSearchSlotProps) {
  const { touch } = useTouchShell();
  const sprintsOn = useSprintsEnabled();
  const selected = search.selected;
  // A retro is of an item or of a sprint (K4); a card with neither cannot exist, so it gets no board.
  const target = selected ? boardTarget(selected) : undefined;
  const card = target ? selected : null;
  const isFeature = card?.workItem?.type.id === 'feature';
  const highlighted = highlightedRow(search, pointId);
  const inLog = highlighted !== undefined && search.logMatchPointIds.includes(highlighted.id);
  // At 900px and below the open retro is a full screen of its own (SHIP-730); the aside is the desktop's.
  if (touch) {
    // Only when the address names it: the result carries a default retro that a phone must not open on its own.
    return query.selected && card && target ? (
      <OpenRetroView
        project={project}
        search={search}
        pointId={pointId}
        target={target}
        highlighted={highlighted}
        inLog={inLog}
      />
    ) : null;
  }
  return (
    <aside
      data-testid={ids.retrosSelected}
      aria-label="Retrospective"
      className="sticky top-[8.5rem] max-h-[calc(100vh-12rem)] min-w-0 self-start overflow-y-auto"
    >
      {card && target ? (
        <div className="grid gap-2">
          {card.workItem || (sprintsOn && card.sprint) ? (
            <div className="flex flex-wrap gap-2">
              {card.workItem ? (
                <ItemLink
                  projectKey={project.key}
                  itemKey={card.workItem.key}
                  className="btn-ghost"
                >
                  Open {card.workItem.key}
                </ItemLink>
              ) : null}
              {sprintsOn && card.sprint ? (
                <Link
                  className="btn-ghost"
                  to={routePath('sprintRetro', { key: project.key, sprintId: card.sprint.id })}
                >
                  Sprint retro
                </Link>
              ) : null}
              {/* A sprint's own retro names it in the header already. */}
              {!sprintsOn && card.workItem && card.sprint ? (
                <span
                  data-testid={ids.retroSprintName}
                  className="self-center text-[length:var(--text-sm)] text-ink-muted"
                >
                  {card.sprint.name}
                </span>
              ) : null}
            </div>
          ) : null}
          <article
            data-testid={shared.retroCard}
            data-feature={isFeature ? 'true' : 'false'}
            className={`grid min-w-0 gap-2 rounded-md border border-edge bg-panel p-3 ${isFeature ? 'border-l-[3px] border-l-signal' : ''}`}
          >
            <SelectedHeader card={card} />
            <div className="[&>div]:grid-cols-1!">
              <RetroBoard
                columns={cardColumns(card.points)}
                groupByTheme={false}
                filter={() => true}
                note={{ showItem: false, highlightedPointId: highlighted?.id }}
                add={target.add}
                scope={target.scope}
              />
            </div>
            <CompiledFrom items={card.compiledFrom} />
            <FailureLog key={`${card.id}:${inLog}`} log={card.failureLog} defaultOpen={inLog} />
          </article>
        </div>
      ) : (
        <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">
          Select a point to see its whole retro.
        </p>
      )}
    </aside>
  );
}

/** Where a card's board writes: its item, else its sprint, else nowhere. */
function boardTarget(card: RetroCardDto): { add: AddTarget; scope: RetroActionScope } | undefined {
  if (card.workItem) {
    return {
      add: { kind: 'item', workItemId: card.workItem.id },
      scope: { kind: 'item', itemId: card.workItem.id },
    };
  }
  if (card.sprint) {
    return {
      add: cardAddTarget(card, card.sprint.id),
      scope: { kind: 'sprint', sprintId: card.sprint.id },
    };
  }
  return undefined;
}
