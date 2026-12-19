import { useLayoutEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import type { FrameRect } from './frame/frameMessages';
import { designReviewTestIds as ids } from './testIds';

const CARD_WIDTH = 316;
const GAP = 22;

interface Box {
  w: number;
  h: number;
}

const clamp = (value: number, low: number, high: number) =>
  Math.min(Math.max(value, low), Math.max(low, high));

// Places its child card beside `rect` (the frame's CSS pixels, relative to the frame's box), on the right when it fits and on the
// left when it doesn't, and always inside the frame's box whatever numbers the page sent (C2, D14). It fills the frame's box and
// lets clicks through everywhere but the card.
export function CardHost({
  rect,
  gone = false,
  children,
}: {
  rect: FrameRect | null;
  /** The picked part isn't in this version (D33): the card stays, at the top of the frame. */
  gone?: boolean;
  children: ReactNode;
}) {
  const host = useRef<HTMLDivElement>(null);
  const card = useRef<HTMLDivElement>(null);
  const [box, setBox] = useState<Box | null>(null);
  const [height, setHeight] = useState(0);

  useLayoutEffect(() => {
    const element = host.current;
    if (element === null) return undefined;
    const measure = () => setBox({ w: element.clientWidth, h: element.clientHeight });
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  useLayoutEffect(() => {
    const element = card.current;
    if (element === null) return undefined;
    const measure = () => setHeight(element.offsetHeight);
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  const width = box === null ? CARD_WIDTH : Math.min(CARD_WIDTH, box.w);
  let left = 0;
  let top = 0;
  if (box !== null && rect !== null) {
    const onTheRight = rect.x + rect.w + GAP + width <= box.w;
    left = clamp(onTheRight ? rect.x + rect.w + GAP : rect.x - GAP - width, 0, box.w - width);
    top = clamp(rect.y, 0, box.h - height);
  } else if (box !== null && gone) {
    left = Math.max(0, box.w - width - GAP);
    top = GAP;
  }

  return (
    <div
      ref={host}
      data-testid={ids.cardHost}
      className="pointer-events-none absolute inset-0 overflow-hidden"
    >
      <div
        ref={card}
        className="pointer-events-auto absolute z-[5]"
        style={{
          width,
          left,
          top,
          visibility: box === null || (rect === null && !gone) ? 'hidden' : 'visible',
        }}
      >
        {children}
      </div>
    </div>
  );
}
