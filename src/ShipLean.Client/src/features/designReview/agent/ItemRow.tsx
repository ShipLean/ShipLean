import type { BatchItem } from './batchItems';
import { designReviewTestIds as ids } from '../testIds';

// One answer or comment in a batch list: a checkbox when `checked` is given, otherwise a plain row. The text is the page's and
// the person's, so it is rendered as text only.
export function ItemRow({
  item,
  checked,
  onToggle,
}: {
  item: BatchItem;
  checked?: boolean;
  onToggle?: () => void;
}) {
  const chip =
    item.kind === 'answer' ? (
      <span className="justify-self-center rounded-[4px] border border-good px-[3px] font-mono text-[10px] leading-4 font-bold">
        {item.chip}
      </span>
    ) : (
      <span className="grid size-5 place-items-center justify-self-center rounded-full bg-signal text-[10px] font-bold text-signal-ink">
        {item.chip}
      </span>
    );
  return (
    <label
      data-testid={ids.agentItem}
      className="grid grid-cols-[14px_24px_minmax(0,1fr)] items-center gap-2 border-t border-edge/60 px-[9px] py-[5px] text-[length:var(--text-sm)] first:border-t-0 touch:min-h-(--touch-target)"
    >
      {checked === undefined ? (
        <span />
      ) : (
        <input
          type="checkbox"
          className="m-0 accent-signal"
          checked={checked}
          onChange={onToggle}
        />
      )}
      {chip}
      <span className="truncate">{item.text}</span>
    </label>
  );
}
