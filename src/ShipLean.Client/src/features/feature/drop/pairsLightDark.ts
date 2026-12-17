import { canMarkAsMockup } from '@shiplean/core/api/mockupFiles';

export interface ChosenFile {
  name: string;
  type: string;
}

const isPage = (file: ChosenFile) => /\.html?$/i.test(file.name) || /^text\/html/i.test(file.type);

// C2: the theme word is the last light or dark segment of the name before the extension, between . - _ delimiters.
const themeOf = (name: string): { key: string; theme: 'light' | 'dark' } | null => {
  const dot = name.lastIndexOf('.');
  const stem = dot < 0 ? name : name.slice(0, dot);
  const extension = dot < 0 ? '' : name.slice(dot);
  const match = /(^|[._-])(light|dark)(?=[._-]|$)(?!.*[._-](?:light|dark)(?:[._-]|$))/i.exec(stem);
  if (!match) return null;
  const start = match.index + match[1]!.length;
  const word = match[2]!;
  return {
    key: `${stem.slice(0, start)}${stem.slice(start + word.length)}${extension}`.toLowerCase(),
    theme: word.toLowerCase() === 'light' ? 'light' : 'dark',
  };
};

/** True when two chosen pictures differ only in a light/dark word, so the Feature will show them as one screen. */
export function pairsLightDark(files: ChosenFile[]): boolean {
  const seen = new Map<string, Set<string>>();
  for (const file of files.filter((f) => canMarkAsMockup(f.name, f.type) && !isPage(f))) {
    const parsed = themeOf(file.name);
    if (!parsed) continue;
    const themes = seen.get(parsed.key) ?? new Set<string>();
    themes.add(parsed.theme);
    seen.set(parsed.key, themes);
  }
  return [...seen.values()].some((themes) => themes.size === 2);
}
