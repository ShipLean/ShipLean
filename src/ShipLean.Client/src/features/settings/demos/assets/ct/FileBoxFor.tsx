import { AssetFileBox } from '../dialog/AssetFileBox';

/** The file box in one state of an upload, for specs that look at it alone. */
export function FileBoxFor({
  sent,
  total,
  saving,
}: {
  sent: number;
  total: number;
  saving: boolean;
}) {
  return (
    <AssetFileBox
      fileName="board-drag-side-by-side.mp4"
      sizeBytes={total}
      addedLabel={null}
      error={null}
      progress={{ sent, total }}
      saving={saving}
      buttonLabel="Choose another"
      register={() => () => undefined}
      onPick={() => undefined}
      onCancelUpload={() => undefined}
    />
  );
}
