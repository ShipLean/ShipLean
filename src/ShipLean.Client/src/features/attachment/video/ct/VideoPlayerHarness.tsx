import { useState } from 'react';
import { VideoPlayer } from '../VideoPlayer';
import videoFixtureUrl from '../../../../../../ShipLean.TestSupport/DemoFixtures/demo-fixture.mp4?url';

// The player with the fixture (or `src`), recording what it reported to data-* attributes.
export function VideoPlayerHarness({
  src = videoFixtureUrl,
  width = 640,
}: {
  src?: string;
  width?: number;
}) {
  const [duration, setDuration] = useState<number | null>(null);
  const [size, setSize] = useState('');
  const [plays, setPlays] = useState(0);
  const [cannotPlay, setCannotPlay] = useState(0);
  return (
    <div
      data-testid="video-player-harness"
      data-duration={duration ?? ''}
      data-size={size}
      data-first-plays={plays}
      data-cannot-play={cannotPlay}
      style={{ width }}
    >
      <VideoPlayer
        src={src}
        name="checkout-repro.mp4"
        onMetadata={(meta) => {
          setDuration(meta.durationSeconds);
          setSize(`${meta.width}x${meta.height}`);
        }}
        onFirstPlay={() => setPlays((n) => n + 1)}
        onCannotPlay={() => setCannotPlay((n) => n + 1)}
      />
    </div>
  );
}
