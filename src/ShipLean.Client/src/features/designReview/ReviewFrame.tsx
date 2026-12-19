import { useCallback, useEffect, useRef, useState } from 'react';
import { CardHost } from './CardHost';
import { CommentCard } from './comments/CommentCard';
import { parseFrameMessage } from './frame/frameMessages';
import type { ParentMessage } from './frame/frameMessages';
import { useReview } from './reviewState';
import { designReviewTestIds as ids } from './testIds';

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
  } = useReview();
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
    const onMessage = (event: MessageEvent) => {
      if (event.source === null || event.source !== frame.current?.contentWindow) return;
      const message = parseFrameMessage(event.data);
      if (message === null) return;
      switch (message.type) {
        case 'ready':
          setReadySrc(src);
          break;
        case 'choice':
          setLastChoice(message);
          break;
        case 'picked':
          setPick(message);
          setTrackedRect(message.rect);
          break;
        case 'rect':
          setTrackedRect(message.rect);
          break;
        case 'pins':
          setMissingIds(message.missing);
          break;
        case 'pin':
          setSelectedId(message.id);
          break;
        case 'scroll':
          setLastScroll(message.y);
          break;
      }
    };
    window.addEventListener('message', onMessage);
    return () => window.removeEventListener('message', onMessage);
  }, [src, setLastChoice, setPick, setTrackedRect, setMissingIds, setSelectedId, setLastScroll]);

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

  // Track the picked part while its card is open; drop the highlight when it closes.
  useEffect(() => {
    if (!ready) return undefined;
    if (pick !== null) {
      send({ sl: 1, type: 'track', key: PICK_KEY, anchor: pick.anchor });
      return () => {
        send({ sl: 1, type: 'track', key: null });
        send({ sl: 1, type: 'clear' });
      };
    }
    return undefined;
  }, [ready, pick, send]);

  return (
    <div data-testid={ids.frameHost} className="relative size-full min-h-[70vh] touch:min-h-0">
      <iframe
        ref={frame}
        sandbox="allow-scripts allow-forms"
        title={name}
        data-testid={ids.frame}
        src={src}
        className="size-full rounded-[var(--radius-md)] border border-edge bg-white touch:rounded-none touch:border-0"
      />
      {pick !== null && (
        <CardHost rect={trackedRect ?? pick.rect}>
          <CommentCard />
        </CardHost>
      )}
    </div>
  );
}
