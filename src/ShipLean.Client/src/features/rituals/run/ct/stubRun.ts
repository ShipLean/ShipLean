import type { Page } from 'playwright';
import type { RitualRunDetailDto } from '@shiplean/core/api/rituals';

export interface RunRequest {
  method: string;
  /** Path and query, as sent. */
  url: string;
  body: unknown;
}

export interface RunReply {
  status: number;
  json?: unknown;
}

const runRoute = /\/api\/projects\/[^/]+\/rituals\/[^/]+\/runs\/[^/?]+(\/reply|\/stop)?(\?.*)?$/;

/**
 * Stubs the three calls the run panel makes (read, reply, stop) and hands the spec the controls: the run the next read
 * answers, how a write answers, and a gate that holds a write until the spec lets it through, so the order of answers is the
 * spec's.
 */
export async function stubRun(page: Page, initial: RunReply | RitualRunDetailDto) {
  const requests: RunRequest[] = [];
  const control: {
    read: RunReply;
    reply: RunReply;
    stop: RunReply;
    replyGate: Promise<void> | undefined;
    stopGate: Promise<void> | undefined;
  } = {
    read: 'status' in initial ? initial : { status: 200, json: initial },
    reply: { status: 204 },
    stop: { status: 204 },
    replyGate: undefined,
    stopGate: undefined,
  };

  await page.route(runRoute, async (route) => {
    const request = route.request();
    const method = request.method();
    const url = request.url().replace(/^https?:\/\/[^/]+/, '');
    const body = request.postData() === null ? undefined : (request.postDataJSON() as unknown);
    requests.push({ method, url, body });
    const path = url.split('?')[0];
    const answer = async (reply: RunReply, gate: Promise<void> | undefined) => {
      await gate;
      return route.fulfill(
        reply.json === undefined
          ? { status: reply.status }
          : { status: reply.status, json: reply.json },
      );
    };
    if (method === 'GET') return answer(control.read, undefined);
    if (path.endsWith('/reply')) return answer(control.reply, control.replyGate);
    if (path.endsWith('/stop')) return answer(control.stop, control.stopGate);
    return route.abort();
  });

  /** Holds the next reply (or stop) until the returned function is called. */
  const hold = (which: 'reply' | 'stop') => {
    let release: () => void = () => undefined;
    const gate = new Promise<void>((resolve) => {
      release = resolve;
    });
    if (which === 'reply') control.replyGate = gate;
    else control.stopGate = gate;
    return release;
  };

  const setRun = (detail: RitualRunDetailDto) => {
    control.read = { status: 200, json: detail };
  };

  const calls = (suffix: string) =>
    requests.filter(
      (request) => request.method === 'POST' && request.url.split('?')[0].endsWith(suffix),
    );
  const reads = () => requests.filter((request) => request.method === 'GET');

  return { requests, control, hold, setRun, calls, reads };
}
