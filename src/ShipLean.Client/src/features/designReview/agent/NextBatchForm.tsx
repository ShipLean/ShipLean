import { useState } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { ApiRequestError } from '@shiplean/core/api/client';
import type { DesignAgentDto } from '@shiplean/core/api/designReview';
import { designReviewKey, useSendBatch } from '../designReviewQueries';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { resolveBatchItems } from './batchItems';
import type { BatchItem } from './batchItems';
import { batchSummary } from './batchText';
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
  const olderIds = new Set(older.map((item) => item.id));
  // One list, as the prototype draws it: answers, then every comment in pin order. Older open comments start unticked.
  const rank = (item: BatchItem) =>
    item.kind === 'answer' ? 0 : item.chip === '?' ? Infinity : Number(item.chip);
  const all = [...fresh, ...older].sort((a, b) =>
    a.kind === b.kind ? rank(a) - rank(b) : a.kind === 'answer' ? -1 : 1,
  );
  const isChecked = (item: BatchItem) =>
    olderIds.has(item.id) ? ticked.has(item.id) : !unticked.has(item.id);
  const toggle = (item: BatchItem) =>
    olderIds.has(item.id)
      ? setTicked((set) => flip(set, item.id))
      : setUnticked((set) => flip(set, item.id));
  const chosen = all.filter(isChecked);
  const flip = (set: ReadonlySet<string>, id: string) => {
    const next = new Set(set);
    if (!next.delete(id)) next.add(id);
    return next;
  };
  const answers = chosen.filter((item) => item.kind === 'answer').length;
  const what = batchSummary(answers, chosen.length - answers);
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
        // The agent took another sender's batch first: read again so the tab flips to Working at once.
        onError: (error) => {
          if (error instanceof ApiRequestError && error.code === 'design_agent_busy')
            void client.invalidateQueries({
              queryKey: designReviewKey(projectId, itemKey, review.design.name),
            });
        },
        onSuccess: () => {
          setMessage('');
          setUnticked(new Set());
          setTicked(new Set());
        },
      },
    );
  const client = useQueryClient();
  const busy = send.error instanceof ApiRequestError && send.error.code === 'design_agent_busy';

  return (
    <>
      <span className={overline}>Next batch</span>
      {all.length > 0 ? (
        <div
          data-testid={ids.agentNextBatch}
          className="overflow-hidden rounded-control border border-edge bg-panel"
        >
          {all.map((item) => (
            <ItemRow
              key={item.id}
              item={item}
              checked={isChecked(item)}
              onToggle={() => toggle(item)}
            />
          ))}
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
        className="h-16 w-full resize-none rounded-control border border-edge bg-panel p-2 font-[family-name:var(--font-sans)] text-[length:var(--text-sm)] leading-snug text-ink focus-visible:outline-2 focus-visible:outline-signal touch:h-20 touch:text-base"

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
