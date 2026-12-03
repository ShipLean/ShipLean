import { promptsTestIds as ids } from '../testIds';
import { SideHeading } from './SideHeading';

const kb = (bytes: number) => (bytes / 1024).toFixed(1);

// The size against the served limit (D10, SHIP-2444): warns from 90%, an error over the limit.
export function SizeMeter({ bytes, maxBytes }: { bytes: number; maxBytes: number }) {
  const percent = Math.min(100, Math.round((bytes / maxBytes) * 100));
  const over = bytes > maxBytes;
  const warn = !over && bytes >= maxBytes * 0.9;
  const tone = over ? 'bg-alert' : warn ? 'bg-caution' : 'bg-signal';
  const textTone = over ? 'text-alert' : warn ? 'text-caution' : 'text-ink-muted';
  return (
    <section>
      <SideHeading>Size</SideHeading>
      <div
        data-testid={ids.editorSizeMeter}
        role="meter"
        aria-label="Prompt size"
        aria-valuemin={0}
        aria-valuemax={maxBytes}
        aria-valuenow={bytes}
        data-state={over ? 'over' : warn ? 'warn' : 'ok'}
        className="h-1 overflow-hidden rounded-full bg-sunken"
      >
        <div className={`h-full ${tone}`} style={{ width: `${percent}%` }} />
      </div>
      <p
        data-testid={ids.editorSizeText}
        role={over ? 'alert' : undefined}
        className={`m-0 mt-1 ${textTone}`}
      >
        {kb(bytes)} KB of {maxBytes / 1024} KB{over ? ': too large to save' : ''}
      </p>
    </section>
  );
}
