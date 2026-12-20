import type { DemoAssetKind } from '@shiplean/core/api/demos';

export interface AssetGuess {
  name: string;
  kind: DemoAssetKind;
}

const NAME_LIMIT = 120;

const AUDIO = ['mp3', 'wav', 'ogg', 'oga', 'm4a', 'aac', 'flac', 'opus', 'weba'];
const VIDEO = ['mp4', 'mov', 'webm', 'mkv', 'm4v', 'ogv', 'avi'];
const FONT = ['woff', 'woff2', 'ttf', 'otf', 'eot'];
const IMAGE = ['png', 'jpg', 'jpeg', 'gif', 'webp', 'svg', 'avif', 'bmp'];

// A browser leaves the type empty for some files, and gives application/octet-stream for others: then the extension decides.
const isGenericType = (type: string) => type === '' || type === 'application/octet-stream';

function splitName(fileName: string): { base: string; extension: string } {
  const dot = fileName.lastIndexOf('.');
  return dot < 0
    ? { base: fileName, extension: '' }
    : { base: fileName.slice(0, dot), extension: fileName.slice(dot + 1).toLowerCase() };
}

/** The file name as a name for the asset: no extension, dashes and underscores as spaces, first letter in upper case. */
function nameOf(base: string): string {
  const words = base.replace(/[-_]+/g, ' ').replace(/\s+/g, ' ').trim();
  return (words.charAt(0).toUpperCase() + words.slice(1)).slice(0, NAME_LIMIT);
}

type Family = 'audio' | 'video' | 'font' | 'image' | 'other';

function familyOf(type: string, extension: string): Family {
  const lowered = type.toLowerCase();
  if (!isGenericType(lowered)) {
    if (lowered.startsWith('audio/')) return 'audio';
    if (lowered.startsWith('video/')) return 'video';
    if (lowered.startsWith('image/')) return 'image';
    if (lowered.startsWith('font/') || lowered.includes('font')) return 'font';
  }
  if (AUDIO.includes(extension)) return 'audio';
  if (VIDEO.includes(extension)) return 'video';
  if (FONT.includes(extension)) return 'font';
  if (IMAGE.includes(extension)) return 'image';
  return 'other';
}

/** Whether the file is a sound, by its type or, when the browser gave none, its extension. */
export function isAudio(fileName: string, type: string): boolean {
  return familyOf(type, splitName(fileName).extension) === 'audio';
}

/** Whether the file is an MP3, by its type or its extension. */
export function isMp3(fileName: string, type: string): boolean {
  return type.toLowerCase() === 'audio/mpeg' || splitName(fileName).extension === 'mp3';
}

/** The name and kind a chosen file suggests. Any pair is allowed: the person can change both. */
export function guessAsset(fileName: string, type: string): AssetGuess {
  const { base, extension } = splitName(fileName);
  const name = nameOf(base);
  if (extension === 'safetensors') return { name, kind: 'voice' };
  switch (familyOf(type, extension)) {
    case 'audio':
      return { name, kind: 'music' };
    case 'video':
      return { name, kind: 'clip' };
    case 'font':
      return { name, kind: 'font' };
    case 'image':
      return { name, kind: base.toLowerCase().includes('logo') ? 'logo' : 'image' };
    default:
      return { name, kind: 'other' };
  }
}
