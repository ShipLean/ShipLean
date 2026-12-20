import { useRef } from 'react';
import { AssetFileBox } from './AssetFileBox';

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
  const input = useRef<HTMLInputElement>(null);
  return (
    <AssetFileBox
      fileName="board-drag-side-by-side.mp4"
      sizeBytes={total}
      addedLabel={null}
      error={null}
      progress={{ sent, total }}
      saving={saving}
      buttonLabel="Choose another"
      inputRef={input}
      onPick={() => undefined}
      onCancelUpload={() => undefined}
    />
  );
}
