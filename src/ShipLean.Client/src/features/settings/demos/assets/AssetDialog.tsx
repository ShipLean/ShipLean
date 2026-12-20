import type { DemoAssetDto, DemoAssetsDto } from '@shiplean/core/api/demos';
import { Dialog } from '../../../../components/Dialog';
import { demosTestIds as ids } from '../../../demos/testIds';

export interface AssetDialogProps {
  projectId: string;
  assets: DemoAssetsDto;
  /** Null: Add. */
  asset: DemoAssetDto | null;
  onClose: () => void;
}

// TODO: the form that adds or edits an asset (fields, file with progress and cancel, Save, Remove with Undo).
/** Adds an asset, or edits one; it does its own saving, removing, toast and Undo. */
export function AssetDialog({ asset, onClose }: AssetDialogProps) {
  return (
    <Dialog
      title={asset === null ? 'Add asset' : 'Edit asset'}
      testId={ids.demoAssetDialog}
      onClose={onClose}
    >
      {null}
    </Dialog>
  );
}
