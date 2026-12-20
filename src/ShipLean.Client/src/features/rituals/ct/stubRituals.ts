import type { Page } from 'playwright';
import type {
  RitualDto,
  RitualFormDto,
  RitualListDto,
  RitualMarkDto,
  RitualRunDetailDto,
  RitualRunsDto,
  RitualSchedulePreviewDto,
} from '@shiplean/core/api/rituals';
import { ritualFixtures } from '../fixtures';

/** What a write answers: its status and, when it has one, its body. A refusal carries the error body of the API. */
export interface RitualWriteReply {
  status: number;
  json?: unknown;
}

/** Each answer a ritual screen can read; one left out is the pinned fixture. */
export interface RitualReads {
  list?: RitualListDto;
  mark?: RitualMarkDto;
  form?: RitualFormDto;
  ritual?: RitualDto;
  runs?: RitualRunsDto;
  run?: RitualRunDetailDto;
  preview?: RitualSchedulePreviewDto;
}

/** Each write a ritual screen can make; one left out succeeds the way the API does. */
export interface RitualWrites {
  create?: RitualWriteReply;
  update?: RitualWriteReply;
  enabled?: RitualWriteReply;
  runNow?: RitualWriteReply;
  seen?: RitualWriteReply;
  reply?: RitualWriteReply;
  stop?: RitualWriteReply;
}

export interface RitualRequest {
  method: string;
  /** Path and query, as sent. */
  url: string;
  body: unknown;
}

const noContent: RitualWriteReply = { status: 204 };

const routePattern = /\/api\/projects\/[^/?]+\/rituals(?:[/?].*)?$/;

/**
 * Stubs every route of the Rituals API (C4) for a component spec and returns what the screen sent. A request this does not
 * know is aborted, so an unstubbed call fails the spec. Register it after `stubShell`.
 */
export async function stubRituals(page: Page, reads: RitualReads = {}, writes: RitualWrites = {}) {
  const requests: RitualRequest[] = [];
  const read = {
    list: reads.list ?? ritualFixtures.list,
    mark: reads.mark ?? ritualFixtures.mark,
    form: reads.form ?? ritualFixtures.form,
    ritual: reads.ritual ?? ritualFixtures.ritual,
    runs: reads.runs ?? ritualFixtures.runs,
    run: reads.run ?? ritualFixtures.run,
    preview: reads.preview ?? ritualFixtures.preview,
  };

  await page.route(routePattern, async (route) => {
    const request = route.request();
    const method = request.method();
    const url = request.url().replace(/^https?:\/\/[^/]+/, '');
    const body = request.postData() === null ? undefined : (request.postDataJSON() as unknown);
    requests.push({ method, url, body });
    const reply = (answer: RitualWriteReply) =>
      route.fulfill(
        answer.json === undefined
          ? { status: answer.status }
          : { status: answer.status, json: answer.json },
      );

    // What follows `/rituals` in the path: [], ['mark'], [ritualId], [ritualId, 'runs', runId, 'seen'] and so on. The signature
    // names each id as `*`: "GET", "GET mark", "PUT * enabled", "POST * runs * seen".
    const [, tail = ''] = url.split('?')[0].split('/rituals');
    const [first, second, runId, action] = tail.split('/').filter((part) => part !== '');
    const fixedFirst = ['mark', 'form', 'schedule-preview'].includes(first ?? '');
    const signature = [
      method,
      fixedFirst ? first : first === undefined ? undefined : '*',
      second,
      runId === undefined ? undefined : '*',
      action,
    ]
      .filter((part) => part !== undefined)
      .join(' ');

    switch (signature) {
      case 'GET':
        return route.fulfill({ json: read.list });
      case 'GET mark':
        return route.fulfill({ json: read.mark });
      case 'GET form':
        return route.fulfill({ json: read.form });
      case 'POST schedule-preview':
        return route.fulfill({ json: read.preview });
      case 'POST':
        return reply(writes.create ?? { status: 200, json: { id: read.ritual.id } });
      case 'GET *':
        return route.fulfill({ json: read.ritual });
      case 'PUT *':
        return reply(writes.update ?? noContent);
      case 'PUT * enabled':
        return reply(writes.enabled ?? noContent);
      case 'POST * run-now':
        return reply(writes.runNow ?? { status: 200, json: { runId: read.run.run.id } });
      case 'GET * runs':
        return route.fulfill({ json: read.runs });
      case 'GET * runs *':
        return route.fulfill({ json: read.run });
      case 'POST * runs * seen':
        return reply(writes.seen ?? noContent);
      case 'POST * runs * reply':
        return reply(writes.reply ?? noContent);
      case 'POST * runs * stop':
        return reply(writes.stop ?? noContent);
      default:
        return route.abort();
    }
  });

  return { requests };
}
