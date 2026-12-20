import { useEffect, useRef, useState } from 'react';
import type { DemoAssetDto } from '@shiplean/core/api/demos';
import { Dialog } from '../../../../components/Dialog';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetPlayButton } from './AssetPlayButton';
import { AssetRowLayout } from './AssetRowLayout';
import type { Playback } from './playback';
import { CANT_PLAY } from './playError';

/** A clip: the same button, but the clip opens in a dialog with the browser's own video controls (closing stops it). */
export function ClipAssetRow({
  asset,
  playback,
  onEdit,
}: {
  asset: DemoAssetDto;
  playback: Playback;
  onEdit?: () => void;
}) {
  const [duration, setDuration] = useState<number | null>(null);
  const [open, setOpen] = useState(false);
  const [failed, setFailed] = useState(false);

  return (
    <>
      <AssetRowLayout
        asset={asset}
        onEdit={onEdit}
        preview={
          <AssetPlayButton
            label={`Play ${asset.name}`}
            length={duration}
            playing={false}
            disabled={failed}
            onClick={() => {
              // A sound that is playing gives way to the clip.
              playback.setPlayingId(asset.id);
              setOpen(true);
            }}
          >
            <video
              src={asset.contentUrl}
              preload="metadata"
              muted
              hidden
              onLoadedMetadata={(event) => {
                if (Number.isFinite(event.currentTarget.duration))
                  setDuration(event.currentTarget.duration);
              }}
              onError={() => setFailed(true)}
            />
          </AssetPlayButton>
        }
        underName={
          failed ? (
            <p
              data-testid={ids.demoAssetPlayError}
              className="mt-1 text-[length:var(--text-xs)] text-caution"
            >
              {CANT_PLAY}
            </p>
          ) : null
        }
      />
      {open ? <ClipDialog asset={asset} onClose={() => setOpen(false)} /> : null}
    </>
  );
}

function ClipDialog({ asset, onClose }: { asset: DemoAssetDto; onClose: () => void }) {
  const video = useRef<HTMLVideoElement>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    const element = video.current;
    return () => element?.pause();
  }, []);

  return (
    <Dialog
      title={asset.name}
      testId={ids.demoAssetVideoDialog}
      width="min(760px, 100%)"
      onClose={onClose}
    >
      <video
        ref={video}
        data-testid={ids.demoAssetVideo}
        aria-label={asset.name}
        src={asset.contentUrl}
        controls
        autoPlay
        playsInline
        onError={() => setFailed(true)}
        className="max-h-[70vh] w-full rounded-control bg-black"
      />
      {failed ? (
        <p className="mt-2 text-[length:var(--text-sm)] text-caution">{CANT_PLAY}</p>
      ) : null}
    </Dialog>
  );
}
