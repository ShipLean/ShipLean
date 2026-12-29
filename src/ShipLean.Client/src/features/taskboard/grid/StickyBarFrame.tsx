import { useLayoutEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react';
import { taskboardTestIds as ids } from '../testIds';

/**
 * A bar that stays at the top of the page's scroll with the grid moving under it. The grid's column headers stick below the
 * bar, so its height (it grows when the add box opens) is measured and handed down as --sticky-bar-height. At 900px and
 * below the bar scrolls with the page.
 */
export function StickyBarFrame({ bar, children }: { bar: ReactNode; children: ReactNode }) {
  const element = useRef<HTMLDivElement>(null);
  const [height, setHeight] = useState(0);
  useLayoutEffect(() => {
    const node = element.current;
    if (node === null) return undefined;
    // Rounded down: a header a fraction of a pixel under the bar is better than cards showing through a gap.
    const measure = () => setHeight(Math.floor(node.getBoundingClientRect().height));
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(node);
    return () => observer.disconnect();
  }, []);
  return (
    <div style={{ '--sticky-bar-height': `${height}px` } as CSSProperties}>
      {/* A grid wider than the page scrolls sideways past the bar's right edge. The border image paints the bar's
          background on over it, without adding to the scroll width. */}
      <div
        ref={element}
        data-testid={ids.stickyBar}
        className="sticky top-0 z-20 bg-canvas [border-image:conic-gradient(var(--color-canvas)_0_0)_fill_0//0_100vw_0_0] touch:static touch:[border-image:none]"
      >
        {bar}
      </div>
      {children}
    </div>
  );
}
