import type { ReactNode } from 'react';
import { attachmentTestIds as ids } from '../testIds';

const keys: { keys: string[]; does: string }[] = [
  { keys: ['Space', 'K'], does: 'play / pause' },
  { keys: ['J', 'L', '←', '→'], does: '10 s back / forward' },
  { keys: ['<', '>'], does: 'speed' },
  { keys: ['M'], does: 'mute' },
  { keys: ['F'], does: 'fullscreen' },
  { keys: ['I'], does: 'picture in picture' },
];

function Kbd({ children }: { children: ReactNode }) {
  return (
    <kbd className="mr-[3px] inline-block min-w-4 rounded-[3px] border border-b-2 border-white/20 px-1 text-center font-[family-name:var(--font-mono)] text-[10px] leading-[15px] font-semibold text-[#d8dee9]">
      {children}
    </kbd>
  );
}

// The shortcuts line under the player (desktop only: a phone has no keyboard).
export function VideoKeys() {
  return (
    <div
      data-testid={ids.videoKeys}
      aria-label="Keyboard shortcuts"
      className="flex w-full max-w-[1100px] flex-wrap gap-x-3.5 gap-y-1 text-[length:var(--text-xs)] text-[#9aa4b2] touch:hidden"
    >
      {keys.map((row) => (
        <span key={row.does}>
          {row.keys.map((key) => (
            <Kbd key={key}>{key}</Kbd>
          ))}
          {row.does}
        </span>
      ))}
    </div>
  );
}
