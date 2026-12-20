import { formatSize } from '../../../../workItem/side/fileSize';

const MB = 1024 * 1024;

/** "5.0 of 8.1 MB": the total sets the unit, and it is named once. */
export function progressText(sentBytes: number, totalBytes: number): string {
  if (totalBytes >= MB) return `${(sentBytes / MB).toFixed(1)} of ${formatSize(totalBytes)}`;
  if (totalBytes >= 1024) return `${Math.round(sentBytes / 1024)} of ${formatSize(totalBytes)}`;
  return `${sentBytes} of ${formatSize(totalBytes)}`;
}

/** The limit as the server writes it: "25 MB" for a whole number of megabytes. */
export function limitText(maxBytes: number): string {
  return maxBytes % MB === 0 ? `${maxBytes / MB} MB` : formatSize(maxBytes);
}

/** The refusal for a file over the limit; a sound that isn't an MP3 is told how to make one that fits. */
export function tooLargeText(maxBytes: number, soundNotMp3: boolean): string {
  const sentence = `An asset can be at most ${limitText(maxBytes)}.`;
  return soundNotMp3 ? `${sentence} Save the track as an MP3 and try again.` : sentence;
}
