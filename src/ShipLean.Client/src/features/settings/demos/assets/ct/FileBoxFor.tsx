import { AssetFileBox } from '../dialog/AssetFileBox';
import { harnessIds } from './harnessIds';

/** The file box in the middle of an upload, for specs that look at its numbers and bar alone. */
export function FileBoxFor({ sent, total }: { sent: number; total: number }) {
  return (
    <div data-testid={harnessIds.fileBox}>
      <AssetFileBox
        fileName="board-drag-side-by-side.mp4"
        sizeBytes={total}
        addedLabel={null}
        error={null}
        progress={{ sent, total }}
        uploading
        locked
        saving={false}
        buttonLabel="Choose another"
        register={() => () => undefined}
        onPick={() => undefined}
        onCancelUpload={() => undefined}
      />
    </div>
  );
}
