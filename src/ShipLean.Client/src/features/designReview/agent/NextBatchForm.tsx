import { useState } from 'react';
import { ApiRequestError } from '@shiplean/core/api/client';
import type { DesignAgentDto } from '@shiplean/core/api/designReview';
import { useSendBatch } from '../designReviewQueries';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { textareaClass } from '../../workItem/form/inputClasses';
import { resolveBatchItems } from './batchItems';
import { plural } from './batchText';
import { ItemRow } from './ItemRow';

const overline =
  'text-[length:var(--text-2xs)] font-semibold uppercase tracking-wide text-ink-muted';

// What the next batch holds: every new item ticked, older open comments listed unticked, a message, and Send. A batch that is
// refused keeps its items here, so Try again sends them again.
export function NextBatchForm({ agent }: { agent: DesignAgentDto }) {
  const { projectId, itemKey, review, pendingAnswers } = useReview();
  const send = useSendBatch(projectId, itemKey, review.design.name);
  const [unticked, setUnticked] = useState<ReadonlySet<string>>(new Set());
  const [ticked, setTicked] = useState<ReadonlySet<string>>(new Set());
  const [message, setMessage] = useState('');

  const fresh = resolveBatchItems(review, agent.nextBatch);
  const older = resolveBatchItems(review, agent.olderOpen);
  const chosen = [
    ...fresh.filter((item) => !unticked.has(item.id)),
    ...older.filter((item) => ticked.has(item.id)),
  ];
  const flip = (set: ReadonlySet<string>, id: string) => {
    const next = new Set(set);
    if (!next.delete(id)) next.add(id);
    return next;
  };
  const answers = chosen.filter((item) => item.kind === 'answer').length;
  const comments = chosen.length - answers;
  const what =
    [
      answers > 0 && plural(answers, 'answer', 'answers'),
      comments > 0 && plural(comments, 'comment', 'comments'),
    ]
      .filter((part) => part !== false)
      .join(' and ') || 'only your message';
  const text = message.trim();
  const canSend = chosen.length > 0 || text !== '';

  const submit = () =>
    send.mutate(
      {
        workItemId: review.feature.id,
        request: {
          designName: review.design.name,
          items: chosen.map((item) => item.id),
          message: text === '' ? null : text,
        },
      },
      {
        onSuccess: () => {
          setMessage('');
          setUnticked(new Set());
          setTicked(new Set());
        },
      },
    );
  const busy = send.error instanceof ApiRequestError && send.error.code === 'design_agent_busy';

  return (
    <>
      <span className={overline}>Next batch</span>
      {fresh.length + older.length > 0 ? (
        <div
          data-testid={ids.agentNextBatch}
          className="overflow-hidden rounded-control border border-edge bg-panel"
        >
          {fresh.map((item) => (
            <ItemRow
              key={item.id}
              item={item}
              checked={!unticked.has(item.id)}
              onToggle={() => setUnticked((set) => flip(set, item.id))}
            />
          ))}
          {older.length > 0 && (
            <div data-testid={ids.agentOlder}>
              <span className={`${overline} block border-t border-edge/60 px-[9px] pt-1.5`}>
                Older open comments
              </span>
              {older.map((item) => (
                <ItemRow
                  key={item.id}
                  item={item}
                  checked={ticked.has(item.id)}
                  onToggle={() => setTicked((set) => flip(set, item.id))}
                />
              ))}
            </div>
          )}
        </div>
      ) : (
        <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">
          Nothing new. You can still send a message.
        </p>
      )}
      {pendingAnswers > 0 && (
        <p className="m-0 text-[length:var(--text-sm)] text-ink-muted">
          {pendingAnswers === 1
            ? '1 answer isn’t confirmed, so it isn’t sent.'
            : `${String(pendingAnswers)} answers aren’t confirmed, so they aren’t sent.`}
        </p>
      )}
      <textarea
        data-testid={ids.agentMessage}
        aria-label="Message to the agent"
        rows={3}
        placeholder="Anything else for the agent? (optional)"
        className={`${textareaClass} h-auto min-h-0 resize-none font-[family-name:var(--font-sans)] leading-snug touch:text-base`}
        value={message}
        onChange={(event) => setMessage(event.target.value)}
      />
      {send.isError && (
        <p
          data-testid={ids.agentError}
          role="alert"
          className="m-0 text-[length:var(--text-sm)] text-alert"
        >
          {busy
            ? 'The agent is working on a batch. Your items wait for the next one.'
            : send.error.message}
        </p>
      )}
      <div className="flex items-center gap-2">
        <span className="text-[length:var(--text-sm)] text-ink-muted">Sends {what}</span>
        <button
          type="button"
          data-testid={ids.agentSend}
          className="btn-signal ml-auto touch:min-h-(--touch-target)"
          disabled={!canSend || send.isPending}
          onClick={submit}
        >
          {agent.state === 'refused' ? 'Try again' : 'Send to agent'}
        </button>
      </div>
    </>
  );
}
