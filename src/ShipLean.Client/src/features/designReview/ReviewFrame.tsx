import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { DesignAnchor } from '@shiplean/core/api/designReview';
import { CardHost } from './CardHost';
import { CommentCard } from './comments/CommentCard';
import { parseFrameMessage } from './frame/frameMessages';
import type { ParentMessage } from './frame/frameMessages';
import { frameAnswers } from './answers/frameAnswers';
import { viewPending } from './answers/answerText';
import { pinNumber } from './comments/pinNumbers';
import { livePending, useReview } from './reviewState';
import { designReviewTestIds as ids } from './testIds';
import { useTouchLayout } from './useTouchLayout';

// The tracking key of the part a card is open on: a pick or a selected comment's anchor.
const CARD_KEY = 'pick';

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
    addChoice,
    pending,
    frameReady,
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
  // True from a new document (the frame mounts) until its first `rect`; the card waits meanwhile. Set again at each `ready` until its first `rect` (or a pick): the rect held from the old document is stale, so
  // the card stays hidden rather than sit at the old position over a loading frame.
  const [awaitingRect, setAwaitingRect] = useState(true);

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
          setAwaitingRect(true);
          setTrackedRect(null);
          bumpFrameReady();
          break;
        case 'choice': {
          // A settled ask is locked in the page; an unnamed question is always kept.
          const ask = review.asks.find((candidate) => candidate.ref === message.q);
          if (ask !== undefined && ask.settledLabel !== null) break;
          addChoice(message);
          setTab('answers');
          if (touch) setSheet('answers');
          break;
        }
        case 'picked':
          setPick(message);
          setAwaitingRect(false);
          setTrackedRect(message.rect);
          openComments();
          break;
        case 'rect':
          if (message.key === tracked.current) {
            setAwaitingRect(false);
            setTrackedRect(message.rect);
          }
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
    review.asks,
    addChoice,
    setPick,
    setTrackedRect,
    setMissingIds,
    setSelectedId,
    setLastScroll,
  ]);

  useEffect(() => {
    if (ready) send({ sl: 1, type: 'mode', on: mode });
  }, [ready, frameReady, mode, send]);

  // The settled asks and the picks waiting for Confirm, on every new document and every change, whatever tab or sheet is open.
  const answersMap = useMemo(
    () =>
      frameAnswers(
        review.asks,
        review.answers,
        livePending(pending, review.asks).map((choice) => viewPending(choice, review.asks)),
      ),
    [review.asks, review.answers, pending],
  );
  useEffect(() => {
    if (ready) send({ sl: 1, type: 'answers', answers: answersMap });
  }, [ready, frameReady, answersMap, send]);

  // One numbered pin per open comment (numbered by its place among all comments), the selected one on.
  useEffect(() => {
    if (!ready) return;
    const pins = review.comments
      .filter((comment) => comment.resolved === null)
      .map((comment) => ({
        id: comment.id,
        n: pinNumber(review.comments, comment.id),
        anchor: comment.anchor,
        on: comment.id === selectedId,
      }));
    send({ sl: 1, type: 'pins', pins });
  }, [ready, frameReady, review.comments, selectedId, send]);

  // The part the card is on: the picked one, else the selected comment's (its thread opens on a card beside it). The selected
  // comment is keyed by its anchor's text so a refetch of the same comment doesn't re-track.
  const selectedAnchor =
    review.comments.find((comment) => comment.id === selectedId)?.anchor ?? null;
  const selectedKey = selectedAnchor === null ? null : JSON.stringify(selectedAnchor);

  // Track the part while its card is open. Picking another part only moves the tracking: the frame replaces the highlight
  // itself, so no `clear` is sent then. `track null` and `clear` go out only when the card closes.
  useEffect(() => {
    if (!ready) return;
    const anchor =
      pick?.anchor ?? (selectedKey === null ? null : (JSON.parse(selectedKey) as DesignAnchor));
    if (anchor !== null) {
      hadPick.current = true;
      tracked.current = CARD_KEY;
      send({ sl: 1, type: 'track', key: CARD_KEY, anchor });
    } else if (hadPick.current) {
      hadPick.current = false;
      tracked.current = null;
      setTrackedRect(null);
      send({ sl: 1, type: 'track', key: null });
      send({ sl: 1, type: 'clear' });
    }
  }, [ready, frameReady, pick, selectedKey, send, setTrackedRect]);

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
      {!touch &&
        !awaitingRect &&
        (pick !== null || (selectedAnchor !== null && trackedRect !== null)) && (
          <CardHost rect={trackedRect} gone={pick !== null && trackedRect === null}>
            <CommentCard gone={pick !== null && trackedRect === null} />
          </CardHost>
        )}
    </div>
  );
}
