import { promptsTestIds as ids } from '../testIds';
import { SideHeading } from './SideHeading';

const kb = (bytes: number) => (bytes / 1024).toFixed(1);

// One bar against its limit: warns from 90%, an error over the limit.
function Meter(props: {
  name: string;
  bytes: number;
  maxBytes: number;
  testId: string;
  textTestId: string;
  overTestId: string;
}) {
  const { name, bytes, maxBytes, testId, textTestId, overTestId } = props;
  const percent = Math.min(100, Math.round((bytes / maxBytes) * 100));
  const over = bytes > maxBytes;
  const warn = !over && bytes >= maxBytes * 0.9;
  const tone = over ? 'bg-alert' : warn ? 'bg-caution' : 'bg-signal';
  const textTone = over ? 'text-alert' : warn ? 'text-caution' : 'text-ink-muted';
  return (
    <>
      <div
        data-testid={testId}
        role="meter"
        aria-label={name}
        aria-valuemin={0}
        aria-valuemax={maxBytes}
        aria-valuenow={bytes}
        data-state={over ? 'over' : warn ? 'warn' : 'ok'}
        className="h-1 overflow-hidden rounded-full bg-sunken"
      >
        <div className={`h-full ${tone}`} style={{ width: `${percent}%` }} />
      </div>
      <p
        data-testid={over ? overTestId : textTestId}
        role={over ? 'alert' : undefined}
        className={`m-0 mt-1 ${textTone}`}
      >
        {kb(bytes)} KB of {maxBytes / 1024} KB{over ? ': too large to save' : ''}
      </p>
    </>
  );
}

// The size against the served limits (D10, SHIP-2444): the prompt's text, and the file that is open.
export function SizeMeter(props: {
  bytes: number;
  maxBytes: number;
  file?: { name: string; bytes: number; maxBytes: number } | undefined;
}) {
  const { bytes, maxBytes, file } = props;
  return (
    <section>
      <SideHeading>Size</SideHeading>
      {file === undefined ? null : <p className="m-0 mb-1">Prompt text</p>}
      <Meter
        name="Prompt size"
        bytes={bytes}
        maxBytes={maxBytes}
        testId={ids.editorSizeMeter}
        textTestId={ids.editorSizeText}
        overTestId={ids.editorSizeText}
      />
      {file === undefined ? null : (
        <div className="mt-2">
          <p className="m-0 mb-1 [overflow-wrap:anywhere]">{file.name}</p>
          <Meter
            name={`Size of ${file.name}`}
            bytes={file.bytes}
            maxBytes={file.maxBytes}
            testId={ids.fileSizeMeter}
            textTestId={`${ids.fileSizeMeter}-text`}
            overTestId={ids.fileSizeOver}
          />
        </div>
      )}
    </section>
  );
}
