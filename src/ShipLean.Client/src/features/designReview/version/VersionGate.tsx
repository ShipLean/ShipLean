import { useCallback, useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';
import { VersionBanner } from './VersionBanner';

// A new version of this design arrives with the read (a designReviewChanged event refetches it): `review.design` is the newest,
// `shownDesign` is what the frame shows. When nobody is writing and no answer waits, the new one swaps in and the frame goes to
// where the person was; otherwise a banner waits in the panel's slot until they post or cancel, or choose "Show now" (D18).
// A half-written comment survives either way: its draft lives in the review state, not in the frame.
export function VersionGate({ children }: { children: ReactNode }) {
  const {
    review,
    shownDesign,
    setShownDesign,
    remint,
    writing,
    pendingAnswer,
    frameReady,
    lastScroll,
    missingIds,
    setMissingIds,
    setAwaitingRect,
    send,
    bannerSlot,
  } = useReview();
  const latest = review.design;
  const newer =
    latest.attachmentId !== shownDesign.attachmentId && latest.version > shownDesign.version;
  // The swap in flight: the scroll to restore once the new frame says `ready`, and the counter value it must pass.
  const restore = useRef<{ y: number; after: number } | null>(null);
  // The version on screen when the page opened, and the arrived banner the person has dismissed.
  const [openedWith] = useState(shownDesign.version);
  const [dismissed, setDismissed] = useState<number | null>(null);

  const swap = useCallback(() => {
    restore.current = { y: lastScroll, after: frameReady };
    // The old document's outdated report is stale until the new frame sends its own `pins`.
    setMissingIds([]);
    // The new frame's first `rect` has not come: no card says "gone" before it.
    setAwaitingRect(true);
    setShownDesign(latest);
    remint();
  }, [lastScroll, frameReady, setShownDesign, setMissingIds, setAwaitingRect, latest, remint]);

  useEffect(() => {
    if (newer && !writing && !pendingAnswer) swap();
  }, [newer, writing, pendingAnswer, swap]);

  useEffect(() => {
    const pending = restore.current;
    if (pending !== null && frameReady > pending.after) {
      restore.current = null;
      send({ sl: 1, type: 'goto', y: pending.y });
    }
  }, [frameReady, send]);

  if (bannerSlot === null) return <>{children}</>;
  const agentResolved = review.comments.flatMap((comment) =>
    comment.resolved?.byAgent === true && comment.resolved.inVersion === shownDesign.version
      ? [comment.resolved.by]
      : [],
  );
  // An open comment whose last word is the agent's is a question it asked (C2 leaves it open).
  const askedBy = review.comments.flatMap((comment) => {
    const last = comment.replies.at(-1);
    return comment.resolved === null && last?.byAgent === true ? [last.author] : [];
  });
  const outdated = review.comments.filter((comment) => missingIds.includes(comment.id));
  const holding = writing || pendingAnswer;
  const banner =
    newer && holding ? (
      <VersionBanner
        kind="waiting"
        version={latest.version}
        onShow={swap}
        holdBy={writing ? 'comment' : 'answer'}
      />
    ) : !newer && shownDesign.version !== openedWith && dismissed !== shownDesign.version ? (
      <VersionBanner
        kind="here"
        version={shownDesign.version}
        onDismiss={() => setDismissed(shownDesign.version)}
        agent={agentResolved[0] ?? askedBy[0] ?? 'The agent'}
        resolved={agentResolved.length}
        questions={askedBy.length}
        outdated={outdated.map((comment) => ({
          name: comment.author.split(' ')[0] ?? comment.author,
          newer: !comment.sent,
        }))}
        outdatedCount={missingIds.length}
      />
    ) : null;
  return (
    <>
      {children}
      {banner !== null && createPortal(banner, bannerSlot, ids.versionBannerSlot)}
    </>
  );
}
