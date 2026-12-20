import type { DemoAssetDto, DemoAssetKind } from '@shiplean/core/api/demos';

export const KIND_TITLES: Record<DemoAssetKind, string> = {
  music: 'Music',
  voice: 'Voices',
  logo: 'Logos',
  image: 'Images',
  font: 'Fonts',
  clip: 'Clips',
  other: 'Other',
};

/** The line after a group's count, for the kinds that need one. */
export const KIND_LINES: Partial<Record<DemoAssetKind, string>> = {
  voice: 'A sprint demo uses one when its note names the presenter.',
  logo: 'More versions of the logo. Sprint demos use the one under Demo brand.',
};

export interface AssetGroup {
  kind: DemoAssetKind;
  assets: DemoAssetDto[];
}

/** The assets grouped by kind, in the order the server sent them (it sorts by kind, then name). */
export function groupByKind(assets: readonly DemoAssetDto[]): AssetGroup[] {
  const groups: AssetGroup[] = [];
  for (const asset of assets) {
    const group = groups.find((candidate) => candidate.kind === asset.kind);
    if (group === undefined) groups.push({ kind: asset.kind, assets: [asset] });
    else group.assets.push(asset);
  }
  return groups;
}

/** "3:20" from a number of seconds. */
export function clock(seconds: number): string {
  const whole = Math.floor(seconds);
  return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`;
}

/** "PDF" from "guide.pdf"; "FILE" when there is no extension. */
export function extensionLabel(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 && dot < fileName.length - 1
    ? fileName.slice(dot + 1, dot + 6).toUpperCase()
    : 'FILE';
}
