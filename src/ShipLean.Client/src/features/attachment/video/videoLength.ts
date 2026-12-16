/** A duration in seconds as m:ss (h:mm:ss from an hour), rounded down; "—" when there is none yet. */
export function videoLength(seconds: number | null): string {
  if (seconds === null || !Number.isFinite(seconds) || seconds < 0) return '—';
  const total = Math.floor(seconds);
  const s = String(total % 60).padStart(2, '0');
  const minutes = Math.floor(total / 60);
  if (minutes < 60) return `${minutes}:${s}`;
  return `${Math.floor(minutes / 60)}:${String(minutes % 60).padStart(2, '0')}:${s}`;
}

/** The extension in capitals ("MP4"), for the badge and the Type fact. */
export function videoExtension(name: string): string {
  const dot = name.lastIndexOf('.');
  return dot < 0 ? 'VIDEO' : name.slice(dot + 1).toUpperCase();
}
