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
    setShownDesign(latest);
    remint();
  }, [lastScroll, frameReady, setShownDesign, latest, remint]);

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
  const banner = newer ? (
    <VersionBanner
      kind="waiting"
      version={latest.version}
      onShow={swap}
      who={null}
      resolved={0}
      outdated={0}
    />
  ) : shownDesign.version !== openedWith && dismissed !== shownDesign.version ? (
    <VersionBanner
      kind="here"
      version={shownDesign.version}
      onDismiss={() => setDismissed(shownDesign.version)}
      who={agentResolved[0] ?? null}
      resolved={agentResolved.length}
      outdated={missingIds.length}
    />
  ) : null;
  return (
    <>
      {children}
      {banner !== null && createPortal(banner, bannerSlot, ids.versionBannerSlot)}
    </>
  );
}
