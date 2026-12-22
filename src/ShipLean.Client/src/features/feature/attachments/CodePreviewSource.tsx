import { useQuery } from '@tanstack/react-query';
import { File } from '@pierre/diffs/react';
import { ACCEPT_JSON, CLIENT_HEADER, clientId } from '@shiplean/core/api/client';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { platform } from '@shiplean/core/platform';
import { currentThemeType, diffThemes, diffUnsafeCss } from '../../taskChanges/diffTheme';
import { featureTestIds as ids } from '../testIds';
import { codePreviewLimitBytes } from './codeFiles';

class NotTextError extends Error {}

function SourceNotice({ children }: { children: string }) {
  return (
    <p
      data-testid={ids.codePreviewNotice}
      className="m-0 min-w-0 flex-1 px-3 py-6 text-center text-[length:var(--text-sm)] text-ink-muted"
    >
      {children}
    </p>
  );
}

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
  if (text.includes('\0')) throw new NotTextError();
  return text;
}

// The coloured source in the preview. A short file is only as tall as its lines; a long one scrolls.
export function CodePreviewSource({ file }: { file: AttachmentDto }) {
  const tooBig = file.sizeBytes > codePreviewLimitBytes;
  const code = useQuery({
    queryKey: ['attachment-code', file.id],
    queryFn: ({ signal }) => readCode(file.downloadUrl, signal),
    enabled: !tooBig,
    retry: false,
  });

  if (tooBig) return <SourceNotice>This file is too big to show here.</SourceNotice>;
  if (code.isPending) return <SourceNotice>Opening…</SourceNotice>;
  if (code.isError) {
    return (
      <SourceNotice>
        {code.error instanceof NotTextError
          ? 'This file is not text, so it cannot be shown here.'
          : 'This file could not be opened.'}
      </SourceNotice>
    );
  }
  return (
    <File
      file={{ name: file.name, contents: code.data, cacheKey: file.id }}
      options={{
        theme: diffThemes,
        themeType: currentThemeType(),
        disableFileHeader: true,
        overflow: 'scroll',
        unsafeCSS: diffUnsafeCss,
      }}
      className="block max-h-[70dvh] min-w-0 flex-1 overflow-auto"
    />
  );
}
