import { useEffect, useRef, useState, type CSSProperties } from 'react';
import { selectError, usePlayer } from '@videojs/react';
import { NeutralVideoSkin, Video, VideoPlayer as VideoJsRoot } from '@videojs/react/video';
import '@videojs/react/video/neutral-skin.css';
import { attachmentTestIds as ids } from '../testIds';
import { CannotPlay } from './CannotPlay';
import type { VideoPlayerProps } from './VideoPlayer';

// The skin's public properties only (customize-skins.md), mapped to ShipLean tokens.
const skinTheme = {
  '--media-accent-color': 'var(--color-accent)',
  '--media-accent-text-color': 'var(--color-accent-fg)',
  '--media-font-family': 'var(--font-sans)',
  '--media-border-radius': 'var(--radius-md)',
} as CSSProperties;

// Our panel replaces the skin's error dialog: dismiss the dialog's error (feature-error.md) as soon as it is raised.
function DismissSkinError() {
  const error = usePlayer(selectError);
  useEffect(() => {
    if (error?.error) error.dismissError();
  }, [error]);
  return null;
}

export function VideoJsPlayer({
  src,
  name,
  onMetadata,
  onFirstPlay,
  onCannotPlay,
}: VideoPlayerProps) {
  const played = useRef(false);
  const [media, setMedia] = useState<HTMLVideoElement | null>(null);
  const latest = useRef({ onMetadata, onFirstPlay, onCannotPlay });
  useEffect(() => {
    latest.current = { onMetadata, onFirstPlay, onCannotPlay };
  });

  useEffect(() => {
    if (!media) return;
    const reportMetadata = () =>
      latest.current.onMetadata?.({
        durationSeconds: media.duration,
        width: media.videoWidth,
        height: media.videoHeight,
      });
    const reportPlay = () => {
      if (played.current) return;
      played.current = true;
      latest.current.onFirstPlay?.();
    };
    const reportError = () => {
      setFailed(true);
      latest.current.onCannotPlay?.();
    };
    media.addEventListener('loadedmetadata', reportMetadata);
    media.addEventListener('play', reportPlay);
    media.addEventListener('error', reportError);
    // The element can load before this effect runs.
    if (media.readyState >= HTMLMediaElement.HAVE_METADATA) reportMetadata();
    if (media.error) reportError();
    return () => {
      media.removeEventListener('loadedmetadata', reportMetadata);
      media.removeEventListener('play', reportPlay);
      media.removeEventListener('error', reportError);
    };
  }, [media]);

  const [failed, setFailed] = useState(false);

  return (
    <>
      <VideoJsRoot>
        <NeutralVideoSkin className="size-full" style={skinTheme}>
          <Video
            ref={setMedia}
            data-testid={ids.videoElement}
            src={src}
            preload="metadata"
            playsInline
          />
          <DismissSkinError />
        </NeutralVideoSkin>
      </VideoJsRoot>
      {failed ? <CannotPlay src={src} name={name} /> : null}
    </>
  );
}
