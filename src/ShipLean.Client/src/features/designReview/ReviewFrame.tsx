import { useCallback, useEffect, useRef, useState } from 'react';
import { CardHost } from './CardHost';
import { CommentCard } from './comments/CommentCard';
import { parseFrameMessage } from './frame/frameMessages';
import type { ParentMessage } from './frame/frameMessages';
import { useReview } from './reviewState';
import { designReviewTestIds as ids } from './testIds';
import { useTouchLayout } from './useTouchLayout';

// The tracking key of the part a card is open on.
const PICK_KEY = 'pick';

// The design in its sandbox (allow-scripts and allow-forms, never allow-same-origin: the page can't reach the app or act for a
// person, D20). Messages from it are accepted only when they come from this frame's window and parseFrameMessage passes them;
// the parent never sends anything but C2's parent messages, and never anything from outside the design.
export function ReviewFrame({ baseUrl, name }: { baseUrl: string; name: string }) {
  const {
    review,
    selectedId,
    setSelectedId,
    pick,
    setPick,
    setTrackedRect,
    trackedRect,
    setLastChoice,
    mode,
    setLastScroll,
    setMissingIds,
    send,
    registerSend,
    bumpFrameReady,
    setTab,
    setSheet,
  } = useReview();
  const touch = useTouchLayout();
  // The key the frame is tracking now (null when nothing is): a `rect` for any other key is stale and ignored.
  const tracked = useRef<string | null>(null);
  const hadPick = useRef(false);
  const frame = useRef<HTMLIFrameElement>(null);
  const [readySrc, setReadySrc] = useState<string | null>(null);

  const post = useCallback((message: ParentMessage) => {
    frame.current?.contentWindow?.postMessage(message, '*');
  }, []);

  // The frame is a new document whenever its URL changes: it says `ready` again.
  const src = baseUrl + encodeURIComponent(name);
  const ready = readySrc === src;

  useEffect(() => {
    registerSend(ready ? post : null);
    return () => registerSend(null);
  }, [ready, post, registerSend]);

  useEffect(() => {
    // A pick or a pin goes to the Comments tab, or to its sheet on a phone.
    const openComments = () => {
      setTab('comments');
      if (touch) setSheet('comments');
    };
    const onMessage = (event: MessageEvent) => {
      if (event.source === null || event.source !== frame.current?.contentWindow) return;
      const message = parseFrameMessage(event.data);
      if (message === null) return;
      switch (message.type) {
        case 'ready':
          setReadySrc(src);
          bumpFrameReady();
          break;
        case 'choice':
          setLastChoice(message);
          break;
        case 'picked':
          setPick(message);
          setTrackedRect(message.rect);
          openComments();
          break;
        case 'rect':
          if (message.key === tracked.current) setTrackedRect(message.rect);
          break;
        case 'pins':
          setMissingIds(message.missing);
          break;
        case 'pin':
          setSelectedId(message.id);
          openComments();
          break;
        case 'scroll':
          setLastScroll(message.y);
          break;
      }
    };
    window.addEventListener('message', onMessage);
    return () => window.removeEventListener('message', onMessage);
  }, [
    src,
    touch,
    bumpFrameReady,
    setTab,
    setSheet,
    setLastChoice,
    setPick,
    setTrackedRect,
    setMissingIds,
    setSelectedId,
    setLastScroll,
  ]);

  useEffect(() => {
    if (ready) send({ sl: 1, type: 'mode', on: mode });
  }, [ready, mode, send]);

  // One numbered pin per open comment, the selected one on.
  useEffect(() => {
    if (!ready) return;
    const pins = review.comments
      .filter((comment) => comment.resolved === null)
      .map((comment, index) => ({
        id: comment.id,
        n: index + 1,
        anchor: comment.anchor,
        on: comment.id === selectedId,
      }));
    send({ sl: 1, type: 'pins', pins });
  }, [ready, review.comments, selectedId, send]);

  // Track the picked part while its card is open. Picking another part only moves the tracking: the frame replaces the highlight
  // itself, so no `clear` is sent then. `track null` and `clear` go out only when the card closes.
  useEffect(() => {
    if (!ready) return;
    if (pick !== null) {
      hadPick.current = true;
      tracked.current = PICK_KEY;
      send({ sl: 1, type: 'track', key: PICK_KEY, anchor: pick.anchor });
    } else if (hadPick.current) {
      hadPick.current = false;
      tracked.current = null;
      send({ sl: 1, type: 'track', key: null });
      send({ sl: 1, type: 'clear' });
    }
  }, [ready, pick, send]);

  return (
    <div data-testid={ids.frameHost} className="relative size-full">
      <iframe
        ref={frame}
        sandbox="allow-scripts allow-forms"
        title={name}
        data-testid={ids.frame}
        src={src}
        className="size-full rounded-[var(--radius-md)] border border-edge bg-white touch:rounded-none touch:border-0"
      />
      {!touch && pick !== null && trackedRect !== null && (
        <CardHost rect={trackedRect}>
          <CommentCard />
        </CardHost>
      )}
    </div>
  );
}
