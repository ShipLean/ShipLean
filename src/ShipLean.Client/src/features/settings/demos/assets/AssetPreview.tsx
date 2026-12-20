import type { DemoAssetDto } from '@shiplean/core/api/demos';
import { demosTestIds as ids } from '../../../demos/testIds';
import { extensionLabel } from './assetKinds';
import { PREVIEW_BOX } from './AssetRowLayout';

// The chequered ground of the mock-ups, so a logo with a see-through background shows.
const CHEQUERED =
  'bg-[repeating-conic-gradient(#8592a8_0_25%,#93a0b4_0_50%)] bg-[length:12px_12px]';

/** What a row shows for a file the page doesn't play: its picture, a font sample, a voice label or its extension. */
export function AssetPreview({ asset }: { asset: DemoAssetDto }) {
  if (asset.preview === 'image') {
    const chequered = asset.kind === 'image' || asset.kind === 'logo';
    return (
      <span
        data-testid={ids.demoAssetPreview}
        className={`${PREVIEW_BOX} ${chequered ? CHEQUERED : 'bg-sunken'}`}
      >
        <img
          src={asset.contentUrl}
          alt=""
          className={`size-full ${asset.kind === 'logo' ? 'object-contain p-1' : 'object-cover'}`}
        />
      </span>
    );
  }
  return (
    <span
      data-testid={ids.demoAssetPreview}
      className={`${PREVIEW_BOX} bg-sunken font-semibold ${asset.kind === 'font' ? 'text-[21px] tracking-[-0.02em]' : 'text-[13px]'}`}
    >
      {label(asset)}
    </span>
  );
}

function label(asset: DemoAssetDto): string {
  if (asset.kind === 'font') return 'Aa';
  if (asset.kind === 'voice') return 'Voice';
  return extensionLabel(asset.fileName);
}
