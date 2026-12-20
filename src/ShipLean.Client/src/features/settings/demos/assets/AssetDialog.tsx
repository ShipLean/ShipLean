import type { DemoAssetDto, DemoAssetsDto } from '@shiplean/core/api/demos';
import { Dialog } from '../../../../components/Dialog';
import { useTouchShell } from '../../../../touch/useTouchShell';
import { demosTestIds as ids } from '../../../demos/testIds';
import { AssetFields } from './dialog/AssetFields';
import { AssetFileBox } from './dialog/AssetFileBox';
import { useAssetDialog } from './dialog/useAssetDialog';

export interface AssetDialogProps {
  projectId: string;
  assets: DemoAssetsDto;
  /** Null: Add. */
  asset: DemoAssetDto | null;
  onClose: () => void;
}

/** Adds an asset, or edits one; it does its own saving, removing, toast and Undo. */
export function AssetDialog(props: AssetDialogProps) {
  const { touch } = useTouchShell();
  const dialog = useAssetDialog(props);
  const { opened, live, file, phase } = dialog;
  const editing = opened !== null;
  const withFile = file !== null;
  const saveLabel = phase !== 'idle' && !withFile ? 'Saving…' : editing ? 'Save' : 'Add asset';

  const save = (
    <button
      type="button"
      data-testid={ids.demoAssetSave}
      className="btn-signal touch:min-h-[var(--touch-target)]"
      // While saving it stays focusable (aria-disabled): a disabled button would drop focus out of the dialog, and Esc
      // would stop reaching it.
      disabled={!dialog.canSave && !dialog.busy}
      aria-disabled={dialog.busy ? true : undefined}
      onClick={() => void dialog.save()}
    >
      {saveLabel}
    </button>
  );

  const fileBox = (
    <AssetFileBox
      fileName={file?.name ?? live?.fileName ?? null}
      sizeBytes={file?.size ?? live?.sizeBytes ?? null}
      addedLabel={file === null ? (live?.addedLabel ?? null) : null}
      error={dialog.fileError}
      progress={dialog.progress}
      uploading={withFile && phase !== 'idle'}
      locked={dialog.busy}
      saving={phase === 'saving' && withFile}
      buttonLabel={withFile ? 'Choose another' : editing ? 'Replace file' : 'Choose a file'}
      register={dialog.register}
      onPick={dialog.pick}
      onCancelUpload={dialog.cancelUpload}
    />
  );

  const generalRefusal =
    dialog.refusal !== null && dialog.refusal.field === null ? dialog.refusal.message : null;

  return (
    <Dialog
      title={editing ? 'Edit asset' : 'Add asset'}
      testId={ids.demoAssetDialog}
      width="520px"
      onClose={dialog.close}
      primaryAction={touch ? save : undefined}
      footer={
        <>
          {editing ? (
            <button
              type="button"
              data-testid={ids.demoAssetRemove}
              className="btn text-alert"
              disabled={dialog.busy}
              onClick={() => void dialog.removeAsset()}
            >
              Remove
            </button>
          ) : null}
          <span className="flex-1" />
          <button
            type="button"
            data-testid={ids.demoAssetCancel}
            className="btn"
            onClick={dialog.close}
          >
            Cancel
          </button>
          {touch ? null : save}
        </>
      }
    >
      <div className="grid min-w-0 gap-[13px]">
        {fileBox}
        <AssetFields
          values={dialog.values}
          locked={dialog.busy}
          refusal={dialog.refusal}
          register={dialog.register}
          onChange={dialog.change}
        />
        {generalRefusal === null ? null : (
          <p
            data-testid={ids.demoAssetError}
            role="alert"
            className="m-0 text-[length:var(--text-xs)] text-alert"
          >
            {generalRefusal}
          </p>
        )}
        {/* One short announcement per stage: the bar's numbers change too often to be read out. */}
        <p role="status" className="sr-only">
          {phase === 'sending' ? 'Uploading the file.' : phase === 'saving' ? 'Saving…' : ''}
        </p>
      </div>
    </Dialog>
  );
}
