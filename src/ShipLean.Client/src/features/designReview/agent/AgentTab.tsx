import { useState } from 'react';
import { showToast } from '../../../components/toastStore';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { EndButton } from './EndButton';
import { NextBatchForm } from './NextBatchForm';
import { WorkingSection } from './WorkingSection';
import { useTouchLayout } from '../useTouchLayout';

// The design's agent (D16): what goes in the next batch, Send, and while it works what is with it and what came too late.
// The tab exists only when `review.agent` is set. The relay's message and the parser's reason are shown as text only.
export function AgentTab() {
  const { review } = useReview();
  const agent = review.agent;
  const touch = useTouchLayout();
  const [notice, setNotice] = useState(false);
  if (agent === null) return null;
  const MESSAGE = 'Session ended. The next batch starts a new one.';
  // A toast on desktop. On a phone the sheet sits above toasts, so the same words show inline.
  const ended = () => (touch ? setNotice(true) : showToast(MESSAGE));
  const working = agent.state === 'working';

  return (
    <div data-testid={ids.agentState} data-state={agent.state} className="grid gap-2 p-3">
      {working ? (
        <WorkingSection agent={agent} />
      ) : (
        <>
          {agent.state === 'refused' && (
            <div
              data-testid={ids.agentStateRefused}
              role="alert"
              className="rounded-control border-l-[3px] border-alert bg-alert/10 px-2.5 py-2 text-[length:var(--text-sm)]"
            >
              <b>The agent didn’t take this batch.</b>{' '}
              <span data-testid={ids.agentDetail} className="break-words">
                {agent.detail}
              </span>{' '}
              Nothing was lost.
            </div>
          )}
          {agent.state === 'failed' && (
            <div
              data-testid={ids.agentStateFailed}
              role="alert"
              className="rounded-control border-l-[3px] border-alert bg-alert/10 px-2.5 py-2 text-[length:var(--text-sm)]"
            >
              <b>The agent couldn’t finish this batch.</b>
              {agent.detail !== null && agent.detail !== '' && (
                <>
                  {' '}
                  <span data-testid={ids.agentDetail} className="break-words">
                    {agent.detail}
                  </span>
                </>
              )}
            </div>
          )}
          {agent.state === 'waiting' && (
            <div className="flex min-w-0 flex-wrap items-center gap-2 text-[length:var(--text-sm)]">
              <span aria-hidden className="size-2 flex-none rounded-full bg-ink-muted" />
              <b data-testid={ids.agentStateWaiting} className="font-semibold">
                {review.agentName} is waiting
              </b>
              <span className="text-[length:var(--text-xs)] text-ink-muted">nothing running</span>
              <EndButton label="End session" testId={ids.agentEnd} onEnded={ended} />
            </div>
          )}
          {notice && touch && (
            <p role="status" className="m-0 text-[length:var(--text-sm)] text-ink-muted">
              {MESSAGE}
            </p>
          )}
          <NextBatchForm agent={agent} />
        </>
      )}
    </div>
  );
}
