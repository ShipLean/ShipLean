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

export interface UploadProgress {
  sent: number;
  total: number;
}

export interface UploadStage {
  /** Null when there is nothing to draw a bar for: the file has no bytes. */
  progress: UploadProgress | null;
  /** Every byte is sent and the server has not answered. */
  saving: boolean;
}

/** The stage when the request starts. A file of 0 bytes has nothing to send: it goes straight to saving. */
export function uploadStart(fileSize: number): UploadStage {
  return fileSize > 0
    ? { progress: { sent: 0, total: fileSize }, saving: false }
    : { progress: null, saving: true };
}

/**
 * The stage after a progress event. A browser may report no total (0 or less): the file's size stands in, so the bar
 * and the text never get a total of 0. Saving starts only when the total is above 0 and every byte is sent.
 */
export function uploadStep(sentBytes: number, totalBytes: number, fileSize: number): UploadStage {
  const total = totalBytes > 0 ? totalBytes : fileSize;
  if (total <= 0) return { progress: null, saving: false };
  const sent = Math.min(Math.max(sentBytes, 0), total);
  return { progress: { sent, total }, saving: sent >= total };
}
