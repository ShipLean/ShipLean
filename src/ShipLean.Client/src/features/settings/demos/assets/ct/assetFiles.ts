import type { Page, Route } from 'playwright';
import { assets } from './assetsData';

/** A mono 8 kHz 16-bit WAV of silence, `seconds` long: the smallest real sound a browser will play. */
export function silentWav(seconds: number): Buffer {
  const rate = 8000;
  const data = Buffer.alloc(seconds * rate * 2);
  const header = Buffer.alloc(44);
  header.write('RIFF', 0);
  header.writeUInt32LE(36 + data.length, 4);
  header.write('WAVEfmt ', 8);
  header.writeUInt32LE(16, 16);
  header.writeUInt16LE(1, 20);
  header.writeUInt16LE(1, 22);
  header.writeUInt32LE(rate, 24);
  header.writeUInt32LE(rate * 2, 28);
  header.writeUInt16LE(2, 32);
  header.writeUInt16LE(16, 34);
  header.write('data', 36);
  header.writeUInt32LE(data.length, 40);
  return Buffer.concat([header, data]);
}

const PICTURE =
  '<svg xmlns="http://www.w3.org/2000/svg" width="160" height="32"><rect width="160" height="32" fill="#2f9e8f"/></svg>';

function answerRange(route: Route, bytes: Buffer, contentType: string) {
  const range = /bytes=(\d+)-(\d*)/.exec(route.request().headers()['range'] ?? '');
  if (range === null) {
    return route.fulfill({ body: bytes, contentType, headers: { 'accept-ranges': 'bytes' } });
  }
  const start = Number(range[1]);
  const end = range[2] === '' ? bytes.length - 1 : Number(range[2]);
  return route.fulfill({
    status: 206,
    body: bytes.subarray(start, end + 1),
    contentType,
    headers: {
      'accept-ranges': 'bytes',
      'content-range': `bytes ${start}-${end}/${bytes.length}`,
    },
  });
}

/**
 * Answers every asset content request a panel makes: sound for the audio and video previews (a browser plays a WAV in
 * either element), a picture for the rest. A url that contains one of `brokenUrls` gets bytes no browser can play, so
 * its element fails to load; a url that contains a key of `secondsByUrl` gets a sound of that length.
 */
export async function stubAssetFiles(
  page: Page,
  options: {
    seconds?: number;
    brokenUrls?: string[];
    secondsByUrl?: Record<string, number>;
  } = {},
) {
  const wavs = new Map<number, Buffer>();
  const wavOf = (seconds: number) => {
    if (!wavs.has(seconds)) wavs.set(seconds, silentWav(seconds));
    return wavs.get(seconds)!;
  };
  await page.route('**/demo-assets/*/content*', (route) => {
    const url = route.request().url();
    const id = /demo-assets\/([^/]+)\/content/.exec(url)?.[1] ?? '';
    const preview = assets.assets.find((asset) => asset.id === id)?.preview;
    if (options.brokenUrls?.some((part) => url.includes(part)) === true) {
      return route.fulfill({ body: 'not a sound', contentType: 'audio/mpeg' });
    }
    if (preview === 'audio' || preview === 'video') {
      const own = Object.entries(options.secondsByUrl ?? {}).find(([part]) => url.includes(part));
      return answerRange(route, wavOf(own?.[1] ?? options.seconds ?? 3), 'audio/wav');
    }
    return route.fulfill({ body: PICTURE, contentType: 'image/svg+xml' });
  });
}
