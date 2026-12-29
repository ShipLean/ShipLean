import { useId } from 'react';
import type { BoardTypeStatesDto } from '@shiplean/core/api/boards';
import type { SprintRef } from '@shiplean/core/api/refs';
import type { CardFieldSettingJson } from '@shiplean/core/api/persisted';
import type { CardDto } from '@shiplean/core/api/views';
import { Avatar } from '../../../components/Avatar';
import { ItemLink } from '../../itemPeek/ItemLink';
import { CardExtraFields } from '../../board/cards/CardExtraFields';
import { lockedNote, stateLockChipText } from '../../../components/stateLock/stateLockText';
import { StateDot } from '../../../components/StateDot';
import { EstimateMark } from '../../../components/estimate/EstimateMark';
import { StateMenu } from '../../../components/StateMenu';
import { RowLock } from '../../backlog/list/ListCell';
import { CutStateName } from '../../sprints/backlog/RowStateMenu';
import { FieldMenu } from '../../workItem/form/FieldMenu';
import { lockedCaretClass } from '../../workItem/form/StateField';
import { TypeIcon } from '../../../components/TypeIcon';
import { taskboardTestIds as ids } from '../testIds';
import { RowToggle } from './RowToggle';
import { useOfferDismissal } from './useOfferDismissal';
import { SprintPill } from './SprintPill';

/** The index card drawn behind a header's content: inset in the cell, which stays the theme surface. */
function CardLayer({ collapsed }: { collapsed: boolean }) {
  return (
    <span
      aria-hidden
      data-testid={ids.rowCard}
      className={`pointer-events-none absolute -z-10 rounded-sm border border-[var(--paper-edge)] bg-[var(--paper)] shadow-[var(--paper-shadow)] ${
        collapsed ? 'inset-[3px_6px_3px_3px]' : 'inset-[5px_8px_5px_5px]'
      }`}
    />
  );
}

/** The header card of a story or bug row: key, points, title, a state picker over the type's states, and the task roll-up. */
export function StoryRowHeader({
  projectKey,
  parent,
  sprint,
  parentStates,
  fields,
  showProgress,
  collapsed,
  offerResolve,
  onToggle,
  onSetState,
  onMoveToResolved,
  compact = false,
  laneCount,
}: {
  projectKey: string;
  parent: CardDto;
  /** The story's sprint on a Feature board (null = Backlog), drawn after the key. Undefined on the Taskboard: no pill. */
  sprint?: SprintRef | null;
  parentStates: BoardTypeStatesDto[];
  /** The Taskboard's Fields settings for this story or bug. */
  fields: Pick<
    CardFieldSettingJson,
    'showKey' | 'showPoints' | 'showAssignee' | 'showEmptyFields' | 'extraFields'
  >;
  /** The Taskboard's annotations setting for this type: the ☑ progress. */
  showProgress: boolean;
  collapsed: boolean;
  /** Every task is closed and the story is not yet Resolved. */
  offerResolve: boolean;
  onToggle: () => void;
  onSetState: (stateId: string) => void;
  /** Sets the story to its first Resolved state; null when its type has none. */
  onMoveToResolved: (() => void) | null;
  /** The phone lane's card (SHIP-722): ▼, type, title, points; then key, state, assignee and progress. */
  compact?: boolean;
  /** On a collapsed phone lane: its tasks on the page on screen. */
  laneCount?: number;
}) {
  const [dismissed, dismiss] = useOfferDismissal(parent.id, offerResolve, compact);
  const lock = parent.stateLock;
  const lockNoteId = useId();
  const rowLock = lock ? <RowLock lock={lock} /> : null;
  const states = parentStates.find((s) => s.type === parent.type.id)?.states ?? [];
  const tasks = parent.rollups.find((r) => r.type === 'task');
  const total = tasks ? tasks.open + tasks.closed : 0;
  const paper = `paper relative isolate ${parent.type.id === 'bug' ? 'paper-bug' : ''}`;
  const offer =
    offerResolve && onMoveToResolved && !dismissed ? (
      <div
        data-testid={ids.rowOffer}
        className="flex flex-wrap items-center gap-1.5 rounded-control border border-good bg-sunken px-2 py-1 text-[length:var(--text-xs)]"
      >
        {/* Compact controls that never break their labels; a narrow card wraps the buttons below the text. */}
        <b className="whitespace-nowrap">All tasks done.</b>
        <button
          type="button"
          data-testid={ids.rowOfferResolve}
          disabled={Boolean(lock)}
          aria-describedby={lock ? lockNoteId : undefined}
          className="btn-signal ml-auto h-[22px] whitespace-nowrap px-[7px] text-[length:var(--text-xs)] touch:h-[var(--touch-target)]"
          onClick={onMoveToResolved}
        >
          {compact ? 'Move to Resolved' : 'Move story to Resolved'}
        </button>
        <button
          type="button"
          data-testid={ids.rowOfferDismiss}
          aria-label="Dismiss"
          className="btn-ghost h-[22px] px-1.5 text-[length:var(--text-xs)] touch:h-[var(--touch-target)] touch:min-w-[var(--touch-target)]"
          onClick={dismiss}
        >
          ✕
        </button>
        {lock ? (
          // In words, not a tooltip: a phone has no hover.
          <span id={lockNoteId} className="basis-full text-ink-muted">
            {lockedNote(lock)}
          </span>
        ) : null}
      </div>
    ) : null;
  // At touch the label is also the sheet's title; there the sheet's note says who holds the state.
  const stateMenu = (label: string) => (
    <FieldMenu
      buttonTestId={ids.rowState}
      buttonLabel={label}
      button={
        lock ? (
          <CutStateName state={parent.state} />
        ) : (
          <StateDot category={parent.state.category} name={parent.state.name} />
        )
      }
    >
      {(close) => (
        <StateMenu
          states={states}
          currentId={parent.state.id}
          lockedNote={lock ? lockedNote(lock) : undefined}
          onClose={close}
          onSelect={(stateId) => {
            close();
            if (stateId !== parent.state.id) onSetState(stateId);
          }}
        />
      )}
    </FieldMenu>
  );
  // A locked picker may shrink, so the lock beside it stays in sight, and it shows the lock where its caret is.
  const lockedPicker = (label: string) => (
    <span className="inline-flex max-w-full min-w-0 items-center gap-2">
      <span
        className={`inline-flex min-w-0 [&>span]:min-w-0 [&_button]:max-w-full [&_button]:min-w-0 ${lockedCaretClass}`}
      >
        {stateMenu(label)}
      </span>
      {rowLock}
    </span>
  );
  const title = (
    <ItemLink
      testId={ids.rowTitle}
      itemKey={parent.key}
      projectKey={projectKey}
      className="block min-w-0 flex-1 truncate leading-[var(--touch-target)] text-ink no-underline"
    >
      {parent.title}
    </ItemLink>
  );
  if (compact && collapsed) {
    return (
      <div
        data-testid={ids.rowHeader}
        className={`${paper} flex min-h-10 items-center gap-1.5 py-0.5 pl-0.5 pr-2.5`}
      >
        <CardLayer collapsed />
        <RowToggle collapsed onToggle={onToggle} label={parent.key} />
        <TypeIcon type={parent.type.id} />
        {title}
        <span
          data-testid={ids.laneCount}
          className="whitespace-nowrap text-[length:var(--text-xs)] text-ink-muted"
        >
          {laneCount ?? 0}
        </span>
        <StateDot category={parent.state.category} name={parent.state.name} />
        {rowLock}
      </div>
    );
  }
  if (compact) {
    return (
      <div
        data-testid={ids.rowHeader}
        className={`${paper} grid grid-cols-[minmax(0,1fr)] pb-1 pl-0.5 pr-2.5 pt-0.5`}
      >
        <CardLayer collapsed={false} />
        <div className="flex min-h-[var(--touch-target)] items-center gap-1.5">
          <RowToggle collapsed={false} onToggle={onToggle} label={parent.key} />
          <TypeIcon type={parent.type.id} />
          <span className="flex min-w-0 flex-1 font-semibold">{title}</span>
          {fields.showPoints && parent.tokens != null ? (
            <span
              data-testid={ids.rowPoints}
              className="mr-1.5 flex-none text-[length:var(--text-xs)]"
            >
              <EstimateMark tokens={parent.tokens} type={parent.type.id} />
            </span>
          ) : fields.showPoints && (parent.points !== null || fields.showEmptyFields) ? (
            <span
              data-testid={ids.rowPoints}
              className="flex-none text-[length:var(--text-xs)] font-semibold"
            >
              {parent.points ?? '–'} pts
            </span>
          ) : null}
        </div>
        <div className="flex min-h-[var(--touch-target)] flex-wrap items-center gap-2 pl-[34px] text-[length:var(--text-xs)]">
          {fields.showKey ? (
            <span className="text-[length:var(--text-2xs)] text-ink-muted">{parent.key}</span>
          ) : null}
          {!fields.extraFields.includes('state')
            ? rowLock
            : lock
              ? lockedPicker(`State of ${parent.key}`)
              : stateMenu(`State of ${parent.key}`)}
          {fields.showAssignee && (parent.assignee !== null || fields.showEmptyFields) ? (
            <Avatar {...(parent.assignee ?? {})} />
          ) : null}
          {total > 0 && showProgress ? (
            <span data-testid={ids.rowProgress} className="whitespace-nowrap text-ink-muted">
              ☑ {tasks?.closed}/{total}
            </span>
          ) : null}
        </div>
        {offer}
      </div>
    );
  }
  if (collapsed) {
    return (
      <div
        data-testid={ids.rowHeader}
        className={`${paper} flex items-center gap-2 py-2 pl-2.5 pr-3.5`}
      >
        <CardLayer collapsed />
        <RowToggle collapsed onToggle={onToggle} label={parent.key} />
        <TypeIcon type={parent.type.id} />
        <span
          data-testid={ids.rowTitle}
          className="flex-1 truncate text-[length:var(--text-sm)] text-ink"
        >
          <ItemLink
            itemKey={parent.key}
            projectKey={projectKey}
            className="text-inherit no-underline hover:underline"
          >
            {parent.title}
          </ItemLink>
        </span>
        <StateDot category={parent.state.category} name={parent.state.name} />
        {rowLock}
      </div>
    );
  }
  // self-start: the card is only as tall as its content; a tall row shows the theme surface below it.
  return (
    // An open state menu has to lie over the rows below, and this card keeps its layers to itself.
    <div
      data-testid={ids.rowHeader}
      className={`${paper} grid gap-1 self-start py-3 pl-3 pr-4 has-[[aria-haspopup=menu][aria-expanded=true]]:z-20`}
    >
      <CardLayer collapsed={false} />
      <div
        className={`flex items-center gap-2 text-[length:var(--text-xs)] text-ink-muted ${parent.tokens != null ? 'flex-wrap' : ''}`}
      >
        <RowToggle collapsed={false} onToggle={onToggle} label={parent.key} />
        <TypeIcon type={parent.type.id} />
        {fields.showKey ? <span>{parent.key}</span> : null}
        {sprint === undefined ? null : <SprintPill sprint={sprint} />}
        <span className="flex-1" />
        {fields.showPoints && parent.tokens != null ? (
          <span data-testid={ids.rowPoints} className="ml-auto inline-flex">
            <EstimateMark tokens={parent.tokens} type={parent.type.id} />
          </span>
        ) : fields.showPoints && (parent.points !== null || fields.showEmptyFields) ? (
          <span data-testid={ids.rowPoints}>{parent.points ?? '–'} pts</span>
        ) : null}
      </div>
      <ItemLink
        testId={ids.rowTitle}
        itemKey={parent.key}
        projectKey={projectKey}
        className="text-[length:var(--text-sm)] text-ink"
      >
        {parent.title}
      </ItemLink>
      <div className="flex min-w-0 items-center gap-2 text-[length:var(--text-xs)]">
        {!fields.extraFields.includes('state') ? (
          rowLock
        ) : lock ? (
          // A select cannot say why it is off, so a locked state takes the menu that does.
          lockedPicker(`State of ${parent.key}: ${parent.state.name}, ${stateLockChipText(lock)}`)
        ) : (
          <select
            data-testid={ids.rowState}
            aria-label={`State of ${parent.key}`}
            className="field"
            value={parent.state.id}
            onChange={(event) => onSetState(event.target.value)}
          >
            {states.map((state) => (
              <option key={state.id} value={state.id}>
                {state.name}
              </option>
            ))}
          </select>
        )}
        {fields.showAssignee && (parent.assignee !== null || fields.showEmptyFields) ? (
          <Avatar {...(parent.assignee ?? {})} />
        ) : null}
        {total === 0 ? (
          <span data-testid={ids.rowNoTasks} className="text-ink-muted">
            No tasks yet
          </span>
        ) : showProgress ? (
          <span data-testid={ids.rowProgress} className="whitespace-nowrap text-ink-muted">
            ☑ {tasks?.closed}/{total}
          </span>
        ) : null}
      </div>
      <CardExtraFields fields={parent.extraFields} />
      {offer}
    </div>
  );
}
