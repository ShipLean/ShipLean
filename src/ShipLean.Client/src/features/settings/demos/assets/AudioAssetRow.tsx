import type { DemoAssetDto } from '@shiplean/core/api/demos';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetPlayButton } from './AssetPlayButton';
import { AssetRowLayout } from './AssetRowLayout';
import { clock } from './assetKinds';
import type { Playback } from './playback';
import { CANT_PLAY } from './playError';
import { useAudioPlayback } from './useAudioPlayback';

/** A sound: the preview is a play button with the length, and a seek bar shows once it has started. */
export function AudioAssetRow({
  asset,
  playback,
  onEdit,
}: {
  asset: DemoAssetDto;
  playback: Playback;
  onEdit?: () => void;
}) {
  const [audio, player] = useAudioPlayback(asset.id, playback);
  return (
    <AssetRowLayout
      asset={asset}
      onEdit={onEdit}
      preview={
        <AssetPlayButton
          label={`${player.playing ? 'Pause' : 'Play'} ${asset.name}`}
          length={player.duration}
          playing={player.playing}
          disabled={player.failed}
          onClick={player.toggle}
        >
          <audio ref={audio} src={asset.contentUrl} preload="metadata" {...player.events} />
        </AssetPlayButton>
      }
      underName={
        <>
          {player.started && player.duration !== null ? (
            <div className="mt-[5px] flex items-center gap-2 text-[length:var(--text-2xs)] text-ink-muted tabular-nums">
              <span>{clock(player.time)}</span>
              <input
                type="range"
                data-testid={ids.demoAssetSeek}
                aria-label={`Position in ${asset.name}`}
                aria-valuetext={`${clock(player.time)} of ${clock(player.duration)}`}
                min={0}
                max={Math.floor(player.duration)}
                step={1}
                value={Math.min(player.time, Math.floor(player.duration))}
                onChange={player.seek}
                className="m-0 h-3.5 min-w-0 flex-1 accent-signal touch:h-8"
              />
              <span>{clock(player.duration)}</span>
            </div>
          ) : null}
          {player.failed ? (
            <p
              data-testid={ids.demoAssetPlayError}
              className="mt-1 text-[length:var(--text-xs)] text-caution"
            >
              {CANT_PLAY}
            </p>
          ) : null}
        </>
      }
    />
  );
}
