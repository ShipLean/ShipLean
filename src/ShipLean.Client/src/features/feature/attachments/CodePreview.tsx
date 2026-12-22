import { useEffect, useState } from 'react';
import { File } from '@pierre/diffs/react';
import type { FileContents } from '@pierre/diffs';
import { ACCEPT_JSON, CLIENT_HEADER, clientId } from '@shiplean/core/api/client';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { platform } from '@shiplean/core/platform';
import { Dialog } from '../../../components/Dialog';
import { currentThemeType, diffThemes, diffUnsafeCss } from '../../taskChanges/diffTheme';
import { featureTestIds as ids } from '../testIds';
import { codePreviewLimitBytes } from './codeFiles';

const arrow =
  'grid size-9 shrink-0 place-items-center rounded-full border border-edge bg-panel text-lg text-ink hover:bg-signal-soft disabled:opacity-30';

const action =
  'mt-3 h-7 rounded-control border border-edge px-3 text-[length:var(--text-sm)] text-ink hover:bg-signal-soft';

type Loaded =
  | { status: 'pending' }
  | { status: 'ready'; text: string }
  | { status: 'too-big' }
  | { status: 'binary' }
  | { status: 'failed' };

const notice: Record<Exclude<Loaded['status'], 'ready'>, string> = {
  pending: 'Opening…',
  'too-big': 'This file is too big to show here.',
  binary: 'This file is not text, so it cannot be shown here.',
  failed: 'This file could not be opened.',
};

// The download URL is a path on this app. Same headers as an API call, so the session cookie and the proxy's
// JSON preference go with it. A NUL means the bytes are not text.
async function readCode(url: string, signal: AbortSignal): Promise<string> {
  const host = platform();
  const response = await fetch(host.apiOrigin() + url, {
    headers: { ...host.authHeaders(), ...ACCEPT_JSON, [CLIENT_HEADER]: clientId },
    credentials: host.credentials(),
    redirect: host.redirect(),
    signal,
  });
  if (!response.ok) throw new Error(String(response.status));
  const text = await response.text();
  if (text.includes('\0')) throw new Error('binary');
  return text;
}

function CodeFile({ file }: { file: AttachmentDto }) {
  const [loaded, setLoaded] = useState<Loaded>(() =>
    file.sizeBytes > codePreviewLimitBytes ? { status: 'too-big' } : { status: 'pending' },
  );

  useEffect(() => {
    if (file.sizeBytes > codePreviewLimitBytes) return;
    const ctrl = new AbortController();
    let cancelled = false;
    readCode(file.downloadUrl, ctrl.signal)
      .then((text) => {
        if (!cancelled) setLoaded({ status: 'ready', text });
      })
      .catch((error: unknown) => {
        if (cancelled || (error instanceof DOMException && error.name === 'AbortError')) return;
        setLoaded({
          status: error instanceof Error && error.message === 'binary' ? 'binary' : 'failed',
        });
      });
    return () => {
      cancelled = true;
      ctrl.abort();
    };
  }, [file.downloadUrl, file.sizeBytes]);

  if (loaded.status !== 'ready') {
    return (
      <p
        data-testid={ids.codePreviewNotice}
        className="m-0 min-w-0 flex-1 px-3 py-6 text-center text-[length:var(--text-sm)] text-ink-muted"
      >
        {notice[loaded.status]}
      </p>
    );
  }
  const contents: FileContents = { name: file.name, contents: loaded.text, cacheKey: file.id };
  return (
    <File
      file={contents}
      options={{
        theme: diffThemes,
        themeType: currentThemeType(),
        disableFileHeader: true,
        overflow: 'scroll',
        unsafeCSS: diffUnsafeCss,
      }}
      className="min-w-0 flex-1"
      style={{ display: 'block', height: '70dvh', overflow: 'hidden' }}
    />
  );
}

// Every source file on the work item, coloured, with left and right arrows when there is more than one.
export function CodePreview({
  files,
  start,
  onClose,
}: {
  files: AttachmentDto[];
  start: number;
  onClose: () => void;
}) {
  const [index, setIndex] = useState(() =>
    Math.min(Math.max(start, 0), Math.max(files.length - 1, 0)),
  );
  const count = files.length;
  const at = Math.min(index, Math.max(count - 1, 0));
  const file = files[at];
  const many = count > 1;

  useEffect(() => {
    if (!many) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'ArrowLeft') setIndex((current) => Math.max(current - 1, 0));
      if (event.key === 'ArrowRight') setIndex((current) => Math.min(current + 1, count - 1));
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [count, many]);

  if (!file) return null;
  return (
    <Dialog title={file.name} onClose={onClose} width="960px">
      <div data-testid={ids.codePreview} className="grid place-items-center">
        <div className="flex w-full items-center gap-2">
          {many ? (
            <button
              type="button"
              aria-label="Previous file"
              data-testid={ids.codePreviewPrev}
              disabled={at === 0}
              className={arrow}
              onClick={() => setIndex((current) => Math.max(current - 1, 0))}
            >
              ‹
            </button>
          ) : null}
          <CodeFile key={file.id} file={file} />
          {many ? (
            <button
              type="button"
              aria-label="Next file"
              data-testid={ids.codePreviewNext}
              disabled={at >= count - 1}
              className={arrow}
              onClick={() => setIndex((current) => Math.min(current + 1, count - 1))}
            >
              ›
            </button>
          ) : null}
        </div>
        {many ? (
          <p
            data-testid={ids.codePreviewCounter}
            className="m-0 mt-2 text-[length:var(--text-sm)] text-ink-muted"
          >
            {at + 1} of {count}
          </p>
        ) : null}
        <div className="flex gap-2">
          <a
            data-testid={ids.codePreviewDownload}
            className={action}
            href={file.downloadUrl}
            download={file.name}
          >
            Download
          </a>
          <button
            type="button"
            data-testid={ids.codePreviewClose}
            className={action}
            onClick={onClose}
          >
            Close
          </button>
        </div>
      </div>
    </Dialog>
  );
}
