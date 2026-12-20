import type { Page, Route } from 'playwright';
import type { DemoAssetDto, DemoAssetKind, DemoAssetsDto } from '@shiplean/core/api/demos';
import { assets as fixtureAssets, settingsWithAssets } from '../ct/assetsData';

export interface Written {
  method: string;
  path: string;
  fields: Record<string, string>;
  /** The file part's name and size; null without one. */
  file: { name: string; size: number } | null;
}

export interface StubOptions {
  /** The list the server starts with. */
  list?: DemoAssetsDto;
  /** Answers a write instead of applying it: a status and a body. */
  refuse?: (write: Written) => { status: number; json: unknown } | undefined;
  /** Writes are applied when they arrive but answered only when `release` is called. */
  hold?: boolean;
  /** With `hold`: the write is not applied; the connection is cut when released. */
  drop?: boolean;
  /** With `hold`: the write is applied, and the connection is cut when released: the answer is lost. */
  cut?: boolean;
}

function parseForm(body: Buffer | null, contentType: string): Pick<Written, 'fields' | 'file'> {
  const fields: Record<string, string> = {};
  let file: Written['file'] = null;
  const boundary = /boundary=(.+)$/.exec(contentType)?.[1];
  if (body === null || boundary === undefined) return { fields, file };
  for (const part of body.toString('latin1').split(`--${boundary}`)) {
    const match =
      /name="([^"]+)"(?:; filename="([^"]*)")?\r\n(?:[^\r\n]+\r\n)*\r\n([\s\S]*)\r\n$/.exec(part);
    if (match === null) continue;
    if (match[2] !== undefined) file = { name: match[2], size: match[3].length };
    else fields[match[1]] = Buffer.from(match[3], 'latin1').toString('utf8');
  }
  return { fields, file };
}

const sentence = (error: string, code: string, field?: string) => ({
  error,
  code,
  ...(field === undefined ? {} : { field }),
});

/** A refusal body as the server writes it. */
export const refusal = (status: number, error: string, code: string, field?: string) => ({
  status,
  json: sentence(error, code, field),
});

/**
 * A small stand-in for the server's asset routes and the settings that carry the list. Every write is recorded; adds,
 * edits, removes and restores change the list the next read answers.
 */
export async function stubAssetApi(page: Page, options: StubOptions = {}) {
  let list: DemoAssetsDto = structuredClone(options.list ?? fixtureAssets);
  const removed = new Map<string, DemoAssetDto>();
  const writes: Written[] = [];
  let reads = 0;
  let next = 1;
  let opened!: () => void;
  const gate = new Promise<void>((resolve) => {
    opened = resolve;
  });

  const apply = (write: Written) => {
    const id = /demo-assets\/([^/?]+)/.exec(write.path)?.[1];
    if (write.method === 'DELETE' && id !== undefined) {
      const gone = list.assets.find((asset) => asset.id === id);
      if (gone !== undefined) removed.set(id, gone);
      list = { ...list, assets: list.assets.filter((asset) => asset.id !== id) };
    } else if (write.path.endsWith('/restore') && id !== undefined) {
      const back = removed.get(id);
      if (back !== undefined) list = { ...list, assets: [...list.assets, back] };
      removed.delete(id);
    } else if (write.method === 'POST' || write.method === 'PUT') {
      const old = list.assets.find((asset) => asset.id === id);
      const made: DemoAssetDto = {
        id: old?.id ?? `new-${next++}`,
        name: write.fields.name,
        kind: write.fields.kind as DemoAssetKind,
        whenToUse: write.fields.whenToUse === '' ? null : write.fields.whenToUse,
        source: write.fields.source === '' ? null : write.fields.source,
        fileName: write.file?.name ?? old?.fileName ?? '',
        contentType: old?.contentType ?? 'application/octet-stream',
        sizeBytes: write.file?.size ?? old?.sizeBytes ?? 0,
        addedLabel: old?.addedLabel ?? 'added Sun 20 Dec 2026 by Priya Shah',
        preview: 'none',
        contentUrl:
          write.file === null && old !== undefined ? old.contentUrl : `/content?v=${next++}`,
      };
      list = {
        ...list,
        assets:
          old === undefined
            ? [...list.assets, made]
            : list.assets.map((a) => (a === old ? made : a)),
      };
    }
  };

  await page.route(/\/api\/projects\/[^/]+\/demo-(settings|assets)/, async (route: Route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (request.method() === 'GET') {
      reads += 1;
      return route.fulfill({ json: { ...settingsWithAssets, assets: list } });
    }
    const write: Written = {
      method: request.method(),
      path,
      ...parseForm(request.postDataBuffer(), request.headers()['content-type'] ?? ''),
    };
    writes.push(write);
    const refused = options.refuse?.(write);
    if (refused !== undefined) return route.fulfill(refused);
    if (options.hold === true) {
      if (options.drop !== true) apply(write);
      await gate;
      if (options.drop === true || options.cut === true) return route.abort('failed');
      return route.fulfill({ json: list }).catch(() => undefined);
    }
    apply(write);
    return route.fulfill({ json: list });
  });

  return {
    writes,
    reads: () => reads,
    list: () => list,
    /** Changes an asset behind the dialog's back, as another person's save would. */
    edit: (id: string, patch: Partial<DemoAssetDto>) => {
      list = {
        ...list,
        assets: list.assets.map((asset) =>
          asset.id === id
            ? {
                ...asset,
                ...patch,
                contentUrl:
                  patch.fileName === undefined ? asset.contentUrl : `/content?v=${next++}`,
              }
            : asset,
        ),
      };
    },
    release: () => opened(),
  };
}
