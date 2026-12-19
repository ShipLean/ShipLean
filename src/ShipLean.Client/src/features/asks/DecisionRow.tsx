import { useState } from 'react';
import { Avatar } from '../../components/Avatar';
import { Chip } from '../../components/Chip';
import { showToast } from '../../components/toastStore';
import { useTouchShell } from '../../touch/useTouchShell';
import type { DecisionDto } from '@shiplean/core/api/asks';
import { DecisionChange } from './DecisionChange';
import { DecisionDiscuss } from './DecisionDiscuss';
import { DecisionHistory } from './DecisionHistory';
import { DecisionMenu } from './DecisionMenu';
import type { AsksRegionProps } from './regions';
import { asksTestIds as ids } from './testIds';
import { useAskWrites } from './useAskWrites';

const tinyButton =
  'inline-flex h-[22px] items-center rounded-control border px-[7px] text-[length:var(--text-xs)] font-medium text-ink hover:bg-signal-soft disabled:opacity-45';

type Editor = 'change' | 'discuss' | null;

// Above 900px a row follows decisions.html .ar (a 28 × 20 badge, the actions beside the first two lines, everything
// under the question in its column). At 900px and below the actions take their own line under the question, as a
// question row's do, so a long question is not squeezed into the width the buttons leave.
const rowClass = {
  desktop:
    'grid grid-cols-[30px_minmax(0,1fr)_auto] items-start gap-x-2 gap-y-0.5 border-t border-edge/60 p-2 first:border-t-0',
  touch:
    'grid grid-cols-[2.25rem_minmax(0,1fr)] items-start gap-x-2 gap-y-1 border-b border-edge/60 py-2 last:border-b-0',
};
const badgeClass =
  'row-span-3 mt-px grid h-5 w-7 place-items-center rounded-sm border font-[family-name:var(--font-mono)] text-[length:var(--text-2xs)] leading-none font-semibold';
const badgeTone = {
  open: 'border-[color-mix(in_srgb,var(--color-warn)_70%,var(--color-border))] bg-[color-mix(in_srgb,var(--color-warn)_14%,var(--color-surface))] text-ink',
  other: 'border-edge bg-panel text-ink-muted',
};
// History, Change and Discuss open under the question (grid column 2); on touch they keep the full row.
const editorClass = 'col-[2/-1] touch:col-[1/-1]';
const struck =
  'text-ink-muted line-through decoration-[color-mix(in_srgb,var(--color-muted)_55%,transparent)]';

function AnswerTag({ decision }: { decision: DecisionDto }) {
  const tag =
    decision.answerKind === 'recommended'
      ? 'Recommended'
      : decision.answerKind === 'own'
        ? 'Own answer'
        : 'Alternative';
  return (
    <span
      data-testid={ids.decisionTag}
      title={
        decision.answerKind === 'own'
          ? 'Written by a person, not one of the listed options (D12)'
          : undefined
      }
    >
      <Chip tone={decision.answerKind === 'recommended' ? 'accent' : 'muted'}>{tag}</Chip>
    </span>
  );
}

// An agent's write shows the agent's name (design: AI avatar), not the person whose token it used.
function SettledBy({ decision }: { decision: DecisionDto }) {
  const { touch } = useTouchShell();
  const who = decision.answeredBy;
  const agent = decision.answeredAgentName;
  if (!who && !agent) return null;
  // Above 900px the row's avatars are 16px and an agent's is the light grey bordered disc (.ar .by .av, .av.agent).
  const size = touch ? 'md' : 'sm';
  return (
    <>
      {agent ? (
        touch ? (
          <Avatar name={`Agent: ${agent}`} initials="AI" />
        ) : (
          <Avatar name={`Agent: ${agent}`} agent size={size} />
        )
      ) : who ? (
        <Avatar {...who} size={size} />
      ) : null}
      <span>
        {agent ?? who?.name} · {decision.answeredAtLabel}
      </span>
    </>
  );
}

function StateLine({ decision }: { decision: DecisionDto }) {
  const { touch } = useTouchShell();
  const by = <SettledBy decision={decision} />;
  const withdrawnNote = [...decision.history].reverse().find((e) => e.kind === 'withdrawn')?.note;
  switch (decision.state) {
    case 'open':
      return (
        <>
          <span title="Agents carry on with the recommended answer. It stays open until someone confirms or changes it.">
            <Chip tone="warn">Going with recommended</Chip>
          </span>
          <span>
            raised by {decision.raisedAgentName ?? decision.raisedBy.name}
            {decision.raisedAgentName ? (
              <>
                {/* The space before the chip is desktop only, so the phone's line wraps as before. */}
                {touch ? null : ' '}
                <Chip tone="purple">Agent</Chip>
              </>
            ) : null}{' '}
            · {decision.raisedAtLabel}
          </span>
        </>
      );
    case 'confirmed':
      return (
        <>
          <Chip tone="ok">✓ Confirmed</Chip>
          {by}
          {decision.fromDescription ? (
            <span title="Recorded from a Markdown table by an agent, with the answer already given in the text">
              · from the description
            </span>
          ) : null}
        </>
      );
    case 'changed':
      return (
        <>
          <Chip tone="accent">Changed</Chip>
          {by}
        </>
      );
    case 'withdrawn':
      return (
        <>
          <Chip>Withdrawn</Chip>
          {decision.answeredAgentName || decision.answeredBy ? (
            <span>
              {decision.answeredAgentName
                ? `${decision.answeredAgentName} (agent)`
                : decision.answeredBy?.name}{' '}
              · {decision.answeredAtLabel}
              {withdrawnNote ? ` · “${withdrawnNote}”` : ''}
            </span>
          ) : null}
        </>
      );
  }
}

// One decision (D<n>): its question, the answer that stands, who settled it, and its actions.
export function DecisionRow({ item, asks, decision }: AsksRegionProps & { decision: DecisionDto }) {
  const writes = useAskWrites(item.projectId, item.key, item.id);
  const { touch } = useTouchShell();
  const [editor, setEditor] = useState<Editor>(null);
  const [historyOpen, setHistoryOpen] = useState(false);
  const withdrawn = decision.state === 'withdrawn';
  const open = decision.state === 'open';
  const toggleEditor = (next: Exclude<Editor, null>) =>
    setEditor((was) => (was === next ? null : next));
  const failed = (error: Error) => showToast(error.message, { tone: 'danger' });
  const hasHistory = decision.history.length > 1 || decision.state === 'changed';
  return (
    <li
      id={decision.label}
      data-testid={ids.decisionRow}
      data-state={decision.state}
      className={touch ? rowClass.touch : rowClass.desktop}
    >
      <span
        data-testid={ids.decisionLabel}
        className={
          touch
            ? 'font-semibold text-ink-muted'
            : `${badgeClass} ${open ? badgeTone.open : badgeTone.other}`
        }
      >
        {decision.label}
      </span>
      <span
        data-testid={ids.decisionQuestion}
        className={
          touch
            ? withdrawn
              ? 'text-ink-muted line-through'
              : 'font-medium'
            : `min-w-0 text-[length:var(--text-sm)] leading-[1.4] break-words ${withdrawn ? struck : 'font-semibold'}`
        }
      >
        {decision.question}
      </span>
      <span
        className={
          touch
            ? 'col-start-2 flex flex-wrap items-center gap-1.5'
            : 'col-start-3 row-span-2 row-start-1 flex items-center gap-1'
        }
      >
        {withdrawn ? null : (
          <>
            {open ? (
              <button
                type="button"
                data-testid={ids.decisionConfirm}
                title={`Accept “${decision.recommended}”`}
                disabled={writes.confirm.isPending}
                className={`${tinyButton} border-edge bg-panel`}
                onClick={() =>
                  writes.confirm.mutate([decision.number], {
                    onSuccess: () =>
                      showToast(`${decision.label} confirmed: “${decision.currentAnswer}”`, {
                        tone: 'ok',
                      }),
                    onError: failed,
                  })
                }
              >
                ✓ Confirm
              </button>
            ) : null}
            <button
              type="button"
              data-testid={ids.decisionChangeButton}
              aria-expanded={editor === 'change'}
              className={`${tinyButton} ${open ? 'border-edge bg-panel' : 'border-transparent'}`}
              onClick={() => toggleEditor('change')}
            >
              Change
            </button>
            <button
              type="button"
              data-testid={ids.decisionDiscussButton}
              aria-expanded={editor === 'discuss'}
              className={`${tinyButton} border-transparent`}
              onClick={() => toggleEditor('discuss')}
            >
              Discuss
            </button>
            <DecisionMenu
              item={item}
              decision={decision}
              onWithdraw={() =>
                writes.withdrawDecision.mutate(decision.number, {
                  onSuccess: () => showToast(`${decision.label} withdrawn. It stays listed.`),
                  onError: failed,
                })
              }
            />
          </>
        )}
      </span>
      {touch ? (
        <span
          data-testid={ids.decisionAnswer}
          className={`col-start-2 flex flex-wrap items-center gap-1.5 ${withdrawn ? 'text-ink-muted line-through' : ''}`}
        >
          <span className="text-[length:var(--text-xs)] text-ink-muted no-underline">
            {withdrawn ? 'Was' : 'Answer'}
          </span>
          <span data-testid={ids.decisionAnswerValue}>{decision.currentAnswer}</span>
          <AnswerTag decision={decision} />
        </span>
      ) : (
        <span
          data-testid={ids.decisionAnswer}
          className="col-start-2 flex flex-wrap items-baseline gap-x-1.5 gap-y-1 text-[length:var(--text-sm)] leading-[1.45]"
        >
          <span className="text-[length:var(--text-2xs)] font-semibold tracking-[.05em] text-ink-muted uppercase">
            {withdrawn ? 'Was' : 'Answer'}
          </span>
          <span
            data-testid={ids.decisionAnswerValue}
            className={`min-w-0 ${withdrawn ? struck : ''}`}
          >
            {decision.currentAnswer}
          </span>
          <AnswerTag decision={decision} />
        </span>
      )}
      <span
        data-testid={ids.decisionState}
        className={`col-start-2 flex flex-wrap items-center gap-1.5 text-[length:var(--text-xs)] text-ink-muted`}
      >
        <StateLine decision={decision} />
        {hasHistory ? (
          <>
            <span>·</span>
            <button
              type="button"
              data-testid={ids.decisionHistoryToggle}
              aria-expanded={historyOpen}
              className="text-ink-muted hover:text-signal hover:underline"
              onClick={() => setHistoryOpen((was) => !was)}
            >
              {historyOpen ? 'Hide history' : `History (${decision.history.length})`}
            </button>
          </>
        ) : null}
      </span>
      {historyOpen ? <DecisionHistory decision={decision} /> : null}
      {editor === 'change' ? (
        <div className={editorClass}>
          <DecisionChange
            item={item}
            asks={asks}
            decision={decision}
            onClose={() => setEditor(null)}
          />
        </div>
      ) : null}
      {editor === 'discuss' ? (
        <div className={editorClass}>
          <DecisionDiscuss
            item={item}
            asks={asks}
            decision={decision}
            onClose={() => setEditor(null)}
          />
        </div>
      ) : null}
    </li>
  );
}
