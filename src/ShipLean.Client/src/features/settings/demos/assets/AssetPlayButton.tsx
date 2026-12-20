import type { ReactNode } from 'react';
import { demosTestIds as ids } from '../../../demos/testIds';
import { clock } from './assetKinds';
import { PREVIEW_BOX } from './AssetRowLayout';

const PLAY = 'M2.5 1.2v9.6L10.5 6z';
const PAUSE = 'M2 1h3v10H2zM7 1h3v10H7z';

/** The preview cell of a sound or a clip: a button with the play sign and the length. */
export function AssetPlayButton({
  label,
  length,
  playing,
  disabled,
  onClick,
  children,
}: {
  /** "Play Cinematic Build": the button's name; "Pause …" while it plays. */
  label: string;
  length: number | null;
  playing: boolean;
  disabled: boolean;
  onClick: () => void;
  /** The hidden media element that reads the length. */
  children: ReactNode;
}) {
  return (
    <span data-testid={ids.demoAssetPreview} className="contents">
      <button
        type="button"
        data-testid={ids.demoAssetPlay}
        aria-label={label}
        disabled={disabled}
        onClick={onClick}
        className={`${PREVIEW_BOX} cursor-pointer grid-flow-col justify-center gap-1.5 bg-panel p-0 text-xs font-medium hover:bg-signal-soft disabled:cursor-default disabled:opacity-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-signal ${playing ? 'border-signal bg-signal-soft' : ''}`}
      >
        <svg
          viewBox="0 0 12 12"
          fill="currentColor"
          aria-hidden="true"
          className="size-[13px] text-signal"
        >
          <path d={playing ? PAUSE : PLAY} />
        </svg>
        {length === null ? null : <span>{clock(length)}</span>}
      </button>
      {children}
    </span>
  );
}
