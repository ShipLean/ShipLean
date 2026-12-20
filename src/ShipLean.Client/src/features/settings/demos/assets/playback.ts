/** Which asset is playing: one at a time, shared by every row of a panel. */
export interface Playback {
  playingId: string | null;
  setPlayingId: (id: string | null) => void;
}
