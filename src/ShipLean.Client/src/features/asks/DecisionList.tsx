import type { AsksRegionProps } from './regions';
import { DecisionRow } from './DecisionRow';

// The Decisions group: every decision in number order. An open one stands as recommended until someone answers it.
export function DecisionList({ item, asks }: AsksRegionProps) {
  if (asks.decisions.length === 0) return null;
  return (
    <div className="grid gap-1">
      <div className="flex items-baseline gap-2 text-[length:var(--text-xs)] text-ink-muted">
        <span className="text-[length:var(--text-2xs)] font-semibold tracking-[.05em] uppercase touch:text-[length:var(--text-xs)] touch:tracking-wide">
          Decisions
        </span>
        <span>{asks.decisions.length}</span>
        <span>· in number order. An open one stands as recommended until someone answers it.</span>
      </div>
      {/* The bordered box of decisions.html .alist; no overflow-hidden, so a row's ⋯ menu can open past the box. */}
      <ul className="m-0 grid list-none rounded-panel border border-edge bg-panel p-0 touch:rounded-none touch:border-0 touch:bg-transparent">
        {asks.decisions.map((decision) => (
          <DecisionRow key={decision.id} item={item} asks={asks} decision={decision} />
        ))}
      </ul>
    </div>
  );
}
