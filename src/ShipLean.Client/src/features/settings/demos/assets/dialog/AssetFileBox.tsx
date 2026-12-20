import type { DragEvent } from 'react';
import { demosTestIds as ids } from '../../../../demos/testIds';
import { formatSize } from '../../../../workItem/side/fileSize';
import type { RegisterField } from './AssetFields';
import { progressText } from './uploadText';

export interface FileBoxProps {
  /** The name and size of what will be saved; null on Add before a file is chosen. */
  fileName: string | null;
  sizeBytes: number | null;
  /** "added 11 Dec 2026 by …", shown on Edit while the current file is kept. */
  addedLabel: string | null;
  /** The refusal for this file: the box turns red and shows it. */
  error: string | null;
  /** The bytes sent so far, while an upload runs. */
  progress: { sent: number; total: number } | null;
  /** Every byte is sent and the server has not answered yet. */
  saving: boolean;
  /** The first word of the button that opens the chooser: Choose a file, Choose another, Replace file. */
  buttonLabel: string;
  register: RegisterField;
  onPick: (file: File) => void;
  onCancelUpload: () => void;
}

/** The file part of the dialog: choose or drop a file, see it, watch it upload, and cancel. */
export function AssetFileBox(props: FileBoxProps) {
  const { fileName, error, progress, saving } = props;
  const uploading = progress !== null;

  const drop = (event: DragEvent) => {
    event.preventDefault();
    const file = event.dataTransfer.files[0];
    if (!uploading && file !== undefined) props.onPick(file);
  };

  const sizeLine =
    props.sizeBytes === null
      ? null
      : [formatSize(props.sizeBytes), props.addedLabel].filter((part) => part !== null).join(' · ');

  return (
    <div className="grid gap-1.5">
      <div
        className={`grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-2.5 gap-y-0.5 rounded-control border px-2.5 py-2 text-[length:var(--text-xs)] ${
          error === null ? 'border-edge' : 'border-alert'
        } ${fileName === null ? 'border-dashed' : ''}`}
        onDragOver={(event) => event.preventDefault()}
        onDrop={drop}
      >
        {fileName === null ? (
          <span className="col-start-1 row-span-2 text-ink-muted">
            Choose a file, or drop it here.
          </span>
        ) : (
          <>
            <b className="font-semibold text-ink [overflow-wrap:anywhere]">{fileName}</b>
            <small
              className="col-start-1 text-[length:var(--text-xs)] text-ink-muted"
              aria-hidden={progress !== null && !saving ? true : undefined}
            >
              {saving
                ? 'Saving…'
                : progress !== null
                  ? progressText(progress.sent, progress.total)
                  : sizeLine}
            </small>
          </>
        )}
        {uploading ? (
          <button
            type="button"
            data-testid={ids.demoAssetUploadCancel}
            className="btn col-start-2 row-span-2 row-start-1"
            aria-label={`Cancel the upload of ${fileName ?? 'the file'}`}
            onClick={props.onCancelUpload}
          >
            Cancel
          </button>
        ) : (
          <label className="btn relative col-start-2 row-span-2 row-start-1 cursor-pointer has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-signal">
            {props.buttonLabel}
            <input
              ref={props.register('file')}
              type="file"
              className="sr-only"
              data-testid={ids.demoAssetFile}
              onChange={(event) => {
                const file = event.target.files?.[0];
                // The same file chosen again after a refusal must still report a change.
                event.target.value = '';
                if (file !== undefined) props.onPick(file);
              }}
            />
          </label>
        )}
        {progress !== null ? (
          <progress
            data-testid={ids.demoAssetProgress}
            className="col-span-full mt-1.5 h-1.5 w-full appearance-none overflow-hidden rounded-full [&::-moz-progress-bar]:bg-signal [&::-webkit-progress-bar]:bg-sunken [&::-webkit-progress-value]:bg-signal"
            aria-label="Upload progress"
            max={progress.total}
            value={progress.sent}
          />
        ) : null}
      </div>
      {error === null ? null : (
        <p
          data-testid={ids.demoAssetFileError}
          role="alert"
          className="m-0 text-[length:var(--text-xs)] text-alert"
        >
          {error}
        </p>
      )}
    </div>
  );
}
