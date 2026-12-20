import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { Platform, UnauthorizedReason } from '../platform';

// A stand-in for the browser's XMLHttpRequest: the test decides when bytes go, and what the server answers.
class FakeXhr {
  static last: FakeXhr;
  method = '';
  url = '';
  headers: Record<string, string> = {};
  withCredentials = false;
  body: unknown = null;
  status = 0;
  responseText = '';
  aborted = false;
  upload: {
    onprogress:
      ((event: { lengthComputable: boolean; loaded: number; total: number }) => void) | null;
  } = {
    onprogress: null,
  };
  onload: (() => void) | null = null;
  onerror: (() => void) | null = null;
  onabort: (() => void) | null = null;

  constructor() {
    FakeXhr.last = this;
  }
  open(method: string, url: string) {
    this.method = method;
    this.url = url;
  }
  setRequestHeader(name: string, value: string) {
    this.headers[name] = value;
  }
  send(body: unknown) {
    this.body = body;
  }
  abort() {
    this.aborted = true;
    this.onabort?.();
  }
  progress(loaded: number, total: number) {
    this.upload.onprogress?.({ lengthComputable: true, loaded, total });
  }
  answer(status: number, text: string) {
    this.status = status;
    this.responseText = text;
    this.onload?.();
  }
}

let upload: typeof import('./upload');
let client: typeof import('./client');
let reasons: UnauthorizedReason[];

beforeEach(async () => {
  vi.resetModules();
  vi.stubGlobal('XMLHttpRequest', FakeXhr);
  const seam = await import('../platform');
  client = await import('./client');
  upload = await import('./upload');
  reasons = [];
  seam.configurePlatform({
    ...seam.platform(),
    onUnauthorized: (reason) => reasons.push(reason),
  } as Platform);
});

afterEach(() => {
  vi.unstubAllGlobals();
});

const send = (options?: Parameters<typeof upload.sendFormWithProgress>[4]) =>
  upload.sendFormWithProgress<{ ok: boolean }>(
    'POST',
    '/api/things',
    new FormData(),
    'Too large.',
    options,
  );

test('sendFormWithProgress_ShouldSendTheFormWithTheSameHeadersAsSendForm', async () => {
  const form = new FormData();
  const pending = upload.sendFormWithProgress('PUT', '/api/things/1', form, 'Too large.');
  const xhr = FakeXhr.last;
  xhr.answer(200, '{"ok":true}');
  await pending;

  expect(xhr.method).toBe('PUT');
  expect(xhr.url).toBe('/api/things/1');
  expect(xhr.body).toBe(form);
  expect(xhr.headers).toEqual({
    Accept: 'application/json',
    [client.CLIENT_HEADER]: client.clientId,
  });
  expect(xhr.withCredentials).toBe(true);
});

test('sendFormWithProgress_WhenTheHostOmitsCredentials_ShouldNotSendThem', async () => {
  const seam = await import('../platform');
  seam.configurePlatform({
    ...seam.platform(),
    apiOrigin: () => 'https://ship.example.com',
    authHeaders: () => ({ Authorization: 'Bearer shl_dev_k3Xq9TbA' }),
    credentials: () => 'omit',
  });
  const pending = upload.sendFormWithProgress('POST', '/api/things', new FormData(), 'Too large.');
  const xhr = FakeXhr.last;
  xhr.answer(200, '{}');
  await pending;

  expect(xhr.url).toBe('https://ship.example.com/api/things');
  expect(xhr.withCredentials).toBe(false);
  expect(xhr.headers.Authorization).toBe('Bearer shl_dev_k3Xq9TbA');
});

test('sendFormWithProgress_ShouldReportEachStepOfTheUpload', async () => {
  const steps: [number, number][] = [];
  const pending = send({ onProgress: (sent, total) => steps.push([sent, total]) });
  const xhr = FakeXhr.last;
  xhr.progress(100, 400);
  xhr.progress(400, 400);
  xhr.answer(200, '{"ok":true}');
  await pending;

  expect(steps).toEqual([
    [100, 400],
    [400, 400],
  ]);
});

test('sendFormWithProgress_WhenTheSizeIsUnknown_ShouldNotReportProgress', async () => {
  const onProgress = vi.fn();
  const pending = send({ onProgress });
  const xhr = FakeXhr.last;
  xhr.upload.onprogress?.({ lengthComputable: false, loaded: 10, total: 0 });
  xhr.answer(200, '{"ok":true}');
  await pending;

  expect(onProgress).not.toHaveBeenCalled();
});

test('sendFormWithProgress_WhenItSucceeds_ShouldResolveWithTheBody', async () => {
  const pending = send();
  FakeXhr.last.answer(200, '{"ok":true}');

  await expect(pending).resolves.toEqual({ ok: true });
});

test('sendFormWithProgress_WhenTheAnswerIsEmpty_ShouldResolveUndefined', async () => {
  const pending = send();
  FakeXhr.last.answer(204, '');

  await expect(pending).resolves.toBeUndefined();
});

test('sendFormWithProgress_WhenTheBodyIsNotJson_ShouldThrowUnreadable', async () => {
  const pending = send();
  FakeXhr.last.answer(200, '<html></html>');

  await expect(pending).rejects.toMatchObject({ status: 200, code: 'internal_error' });
});

test('sendFormWithProgress_WhenRefused_ShouldThrowTheErrorBodyWithItsField', async () => {
  const pending = send();
  FakeXhr.last.answer(
    400,
    JSON.stringify({ error: 'Choose a file to upload.', code: 'validation', field: 'file' }),
  );

  const error = await pending.catch((e: unknown) => e);

  expect(error).toBeInstanceOf(client.ApiRequestError);
  expect(error).toMatchObject({
    status: 400,
    code: 'validation',
    message: 'Choose a file to upload.',
    body: { field: 'file' },
  });
  expect(reasons).toEqual([]);
});

test('sendFormWithProgress_WhenTheSessionEnded_ShouldTellTheHost', async () => {
  const pending = send();
  FakeXhr.last.answer(
    401,
    JSON.stringify({ error: 'Your session ended. Sign in again.', code: 'session_ended' }),
  );

  await expect(pending).rejects.toMatchObject({ status: 401, code: 'session_ended' });
  expect(reasons).toEqual(['session_ended']);
});

test('sendFormWithProgress_WhenA401HasNoBody_ShouldTellTheHostUnauthorized', async () => {
  const pending = send();
  FakeXhr.last.answer(401, '');

  await expect(pending).rejects.toMatchObject({ status: 401 });
  expect(reasons).toEqual(['unauthorized']);
});

test('sendFormWithProgress_When413HasNoBody_ShouldSayTooLarge', async () => {
  const pending = send();
  FakeXhr.last.answer(413, '');

  await expect(pending).rejects.toMatchObject({
    status: 413,
    code: 'validation',
    message: 'Too large.',
  });
});

test('sendFormWithProgress_When413HasAnErrorBody_ShouldKeepIt', async () => {
  const pending = send();
  FakeXhr.last.answer(
    413,
    JSON.stringify({ error: 'An asset can be at most 25 MB.', code: 'validation', field: 'file' }),
  );

  await expect(pending).rejects.toMatchObject({ message: 'An asset can be at most 25 MB.' });
});

test('sendFormWithProgress_WhenTheNetworkFails_ShouldThrowAnApiRequestError', async () => {
  const pending = send();
  FakeXhr.last.onerror?.();

  const error = await pending.catch((e: unknown) => e);

  expect(error).toBeInstanceOf(client.ApiRequestError);
  expect(error).toMatchObject({ status: 0, code: 'internal_error' });
  expect(reasons).toEqual([]);
});

test('sendFormWithProgress_WhenCancelled_ShouldAbortAndRejectWithAnAbortError', async () => {
  const controller = new AbortController();
  const pending = send({ signal: controller.signal });
  const xhr = FakeXhr.last;
  controller.abort();

  await expect(pending).rejects.toMatchObject({ name: 'AbortError' });
  expect(xhr.aborted).toBe(true);
});

test('sendFormWithProgress_WhenAlreadyCancelled_ShouldNotSendAnything', async () => {
  const controller = new AbortController();
  controller.abort();
  FakeXhr.last = undefined as unknown as FakeXhr;

  await expect(send({ signal: controller.signal })).rejects.toMatchObject({ name: 'AbortError' });
  expect(FakeXhr.last).toBeUndefined();
});

test('sendFormWithProgress_WhenItFinishedBeforeACancel_ShouldIgnoreTheCancel', async () => {
  const controller = new AbortController();
  const pending = send({ signal: controller.signal });
  const xhr = FakeXhr.last;
  xhr.answer(200, '{"ok":true}');
  await pending;
  controller.abort();

  expect(xhr.aborted).toBe(false);
});
