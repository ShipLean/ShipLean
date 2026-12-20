import { formatSize } from '../../../../workItem/side/fileSize';

const MB = 1024 * 1024;

/** "5.0 of 8.1 MB": the unit is named once when both numbers share it. */
export function progressText(sentBytes: number, totalBytes: number): string {
  const total = formatSize(totalBytes);
  if (totalBytes >= MB) return `${(sentBytes / MB).toFixed(1)} of ${total}`;
  const sent = formatSize(sentBytes);
  const unit = total.slice(total.indexOf(' '));
  return sent.endsWith(unit) ? `${sent.slice(0, -unit.length)} of ${total}` : `${sent} of ${total}`;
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
