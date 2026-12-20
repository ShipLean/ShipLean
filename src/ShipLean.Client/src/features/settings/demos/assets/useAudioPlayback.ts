import { useEffect, useRef, useState, type ChangeEvent, type ReactEventHandler } from 'react';
import type { Playback } from './playback';

/** One sound's player state, driven by the audio element's own events. */
export function useAudioPlayback(assetId: string, { playingId, setPlayingId }: Playback) {
  const audio = useRef<HTMLAudioElement>(null);
  const [duration, setDuration] = useState<number | null>(null);
  const [time, setTime] = useState(0);
  const [playing, setPlaying] = useState(false);
  const [started, setStarted] = useState(false);
  const [failed, setFailed] = useState(false);

  // Another asset took over: stop this one.
  useEffect(() => {
    if (playingId !== assetId) audio.current?.pause();
  }, [playingId, assetId]);

  // The panel goes away: stop the sound with it.
  useEffect(() => {
    const element = audio.current;
    return () => element?.pause();
  }, []);

  // The file can't be played, or went bad on the way: drop the player and give the turn up.
  const fail = () => {
    audio.current?.pause();
    setPlaying(false);
    setStarted(false);
    setFailed(true);
    if (playingId === assetId) setPlayingId(null);
  };

  const toggle = () => {
    const element = audio.current;
    if (element === null) return;
    if (!element.paused) {
      element.pause();
      return;
    }
    // Take the turn now: a sound that is still starting must not play behind a clip or another sound.
    setPlayingId(assetId);
    element.play().catch((error: unknown) => {
      // A pause while it was starting is not a failure; a file the browser can't decode is.
      if (!(error instanceof DOMException && error.name === 'AbortError')) fail();
    });
  };

  const seek = (event: ChangeEvent<HTMLInputElement>) => {
    const position = Number(event.target.value);
    if (audio.current !== null) audio.current.currentTime = position;
    setTime(position);
  };

  const events: {
    onLoadedMetadata: ReactEventHandler<HTMLAudioElement>;
    onTimeUpdate: ReactEventHandler<HTMLAudioElement>;
    onPlay: ReactEventHandler<HTMLAudioElement>;
    onPause: ReactEventHandler<HTMLAudioElement>;
    onEnded: ReactEventHandler<HTMLAudioElement>;
    onError: ReactEventHandler<HTMLAudioElement>;
  } = {
    onLoadedMetadata: (event) => {
      if (Number.isFinite(event.currentTarget.duration)) setDuration(event.currentTarget.duration);
    },
    onTimeUpdate: (event) => setTime(event.currentTarget.currentTime),
    onPlay: (event) => {
      // The event is queued when play() is asked for: a sound that was stopped since is not playing.
      if (event.currentTarget.paused) return;
      setPlaying(true);
      setStarted(true);
    },
    onPause: () => setPlaying(false),
    onEnded: (event) => {
      event.currentTarget.currentTime = 0;
      setTime(0);
      setPlaying(false);
      setStarted(false);
      setPlayingId(null);
    },
    onError: fail,
  };

  return [audio, { events, duration, time, playing, started, failed, toggle, seek }] as const;
}
