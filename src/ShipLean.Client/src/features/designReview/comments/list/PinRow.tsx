import { useEffect, useRef } from 'react';
import type { DesignCommentDto } from '@shiplean/core/api/designReview';
import { Chip } from '../../../../components/Chip';
import { useReview } from '../../reviewState';
import { designReviewTestIds as ids } from '../../testIds';
import { useTouchLayout } from '../../useTouchLayout';
import { Person } from '../card/Person';
import { pinNumber } from '../pinNumbers';
import { Thread } from '../thread/Thread';
import { ReopenButton } from './ReopenButton';

// One comment in the list: its pin (dashed once outdated, grey once resolved), the part it is on, then the comment and the last
// answer from the agent. A comment with a place in the design opens on its card (D14); an outdated one, and every comment on a
// phone, opens in the list with E3's Thread. Page-supplied text (quote, name, snippet) is text only.
export function PinRow({
  comment,
  outdated = false,
}: {
  comment: DesignCommentDto;
  outdated?: boolean;
}) {
  const { review, selectedId, setSelectedId, selectedGone, pick, send, shownVersion } = useReview();
  const rowRef = useRef<HTMLDivElement>(null);
  const touch = useTouchLayout();
  const on = selectedId === comment.id;
  const resolved = comment.resolved !== null;
  // A resolved comment whose part the frame can't find opens in the list like an outdated one (it has no card to sit on). While
  // a pick is open the card is the pick's, so its part going away says nothing about the selected comment.
  const gone = on && selectedGone && pick === null;
  const full = on && (touch || outdated || gone);
  useEffect(() => {
    if (on) rowRef.current?.scrollIntoView({ block: 'nearest' });
  }, [on]);
  const n = pinNumber(review.comments, comment.id);
  const { quote, name, selector, snippet } = comment.anchor;
  const text = snippetText(snippet);
  const where = quote !== '' ? `“${quote}”` : name !== null && name !== '' ? name : selector;
  const last = comment.replies.at(-1);
  const replies = comment.replies.length;

  const choose = () => {
    setSelectedId(comment.id);
    // An outdated comment has no part in this version to go to.
    if (!outdated) send({ sl: 1, type: 'goto', anchor: comment.anchor });
  };

  return (
    <div
      ref={rowRef}
      data-testid={ids.pinRow}
      data-selected={on}
      data-state={outdated ? 'outdated' : resolved ? 'resolved' : 'open'}
      className={`grid grid-cols-[20px_minmax(0,1fr)] gap-x-2 gap-y-2 border-b border-edge/60 px-3 py-2.5 ${on ? 'border-l-[3px] border-l-signal bg-signal-soft/60 pl-[9px]' : ''}`}
    >
      <span
        data-testid={ids.pinNumber}
        className={`mt-0.5 grid size-5 place-items-center rounded-full text-[10px] font-bold ${outdated || gone ? 'border-[1.5px] border-dashed border-ink-muted text-ink-muted' : resolved ? 'bg-ink-muted text-panel' : 'bg-signal text-signal-ink'}`}
      >
        {n}
      </span>
      <button
        type="button"
        aria-pressed={on}
        className="grid min-w-0 cursor-pointer gap-1 border-0 bg-transparent p-0 text-left text-ink touch:min-h-[var(--touch-target)]"
        onClick={choose}
      >
        <span className="flex min-w-0 items-center gap-2 text-[length:var(--text-xs)] text-ink-muted">
          <span data-testid={ids.pinAnchor} className="min-w-0 truncate">
            {where}
          </span>
          {outdated && <Chip tone="warn">Outdated</Chip>}
          {!resolved && replies > 0 && (
            <span data-testid={ids.threadReplyCount} className="ml-auto flex-none">
              {replies} {replies === 1 ? 'reply' : 'replies'}
            </span>
          )}
        </span>
        {!full && (
          <>
            <Preview comment={comment} />
            {last?.byAgent === true && <Preview reply={last} />}
          </>
        )}
      </button>
      {full && (
        <div className="col-start-2 grid gap-2">
          {(outdated || gone) && (
            <div className="grid gap-1 text-[length:var(--text-xs)] text-ink-muted">
              <span>
                {quote !== ''
                  ? `This text isn’t in v${String(shownVersion)}. The comment was left on v${String(comment.version)}: “${quote}”`
                  : `This part isn’t in v${String(shownVersion)}. The comment was left on v${String(comment.version)}.`}
              </span>
              {text !== '' && <span className="line-clamp-2 break-words">{text}</span>}
            </div>
          )}
          <Thread key={comment.id} comment={comment} />
        </div>
      )}
      {!full && resolved && (
        <div className="col-start-2">
          <ReopenButton comment={comment} />
        </div>
      )}
    </div>
  );
}

// The page's snippet as plain text: parsed into an inert document (no scripts run, no images load) and only its text kept.
function snippetText(snippet: string): string {
  if (snippet === '') return '';
  const doc = new DOMParser().parseFromString(snippet, 'text/html');
  doc.querySelectorAll('script, style, template, noscript').forEach((node) => node.remove());
  return (doc.body.textContent ?? '').replace(/\s+/g, ' ').trim();
}

function Preview({
  comment,
  reply,
}: {
  comment?: DesignCommentDto;
  reply?: DesignCommentDto['replies'][number];
}) {
  const item = reply ?? comment;
  if (item === undefined) return null;
  return (
    <span className={`grid gap-0.5 ${reply === undefined ? '' : 'border-l-2 border-edge pl-2'}`}>
      <Person name={item.author} byAgent={item.byAgent} label={item.createdLabel} />
      <span className="line-clamp-2 text-[length:var(--text-md)] break-words">{item.body}</span>
    </span>
  );
}
