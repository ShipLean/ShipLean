import type { Page } from 'playwright';
import type {
  DesignAnchor,
  DesignAnswerDto,
  DesignCommentDto,
  DesignReviewDto,
  DesignAskDto,
  DesignAgentDto,
} from '@shiplean/core/api/designReview';
import type { FeatureMockupsDto } from '@shiplean/core/api/design';
import { stubShell } from '../../../pages/screenshots/shellStub';
import type { ShellOverrides } from '../../../pages/screenshots/shellStub';
import { designOnShell } from '../../design/ct/designShell';

// The review page's stubs for CT (shared by the lanes and the page-shot tasks): one named state per prototype state of
// design/screens/design-review.html, answering the mock-ups read, the review read, the frame mint, the frame's page and every
// C4 write with C1 fakes. Long names and a 500-character quote are in them on purpose.
export type ReviewStateName =
  'rest' | 'choice' | 'pick' | 'threads' | 'send' | 'working' | 'refused' | 'ready' | 'v4' | 'none';

export const REVIEW_PROJECT = 'p1';
export const REVIEW_ITEM = 'SHIP-104';
export const REVIEW_DESIGN = 'setup-choices.html';
export const REVIEW_FRAME_BASE = '/api/design-frames/tok/';
export const REVIEW_PIN_ID = 'c1';

/** The shell with design review on, for a project that has Design on. */
export const reviewOnShell: ShellOverrides = {
  ...designOnShell,
  projects: (designOnShell.projects ?? []).map((project) => ({
    ...project,
    designReviewEnabled: true,
  })),
};

export const LONG_QUOTE =
  `${'about 2 minutes each, and the skipped steps wait where people already look '.repeat(7)}`.slice(
    0,
    500,
  );
const LONG_NAME = 'Priya Shah-Okonkwo-Ramanathan of the Platform Experience Group';

const anchor = (over: Partial<DesignAnchor> = {}): DesignAnchor => ({
  selector: '#cost-card > p:nth-of-type(2)',
  name: 'Cost card, skipped steps',
  textStart: 12,
  textEnd: 28,
  quote: 'about 2 minutes each',
  snippet:
    '<p>The skipped steps wait where people already look, <mark>about 2 minutes each</mark></p>',
  ...over,
});

const ask = (ref: string, number: number, text: string, settled: string | null): DesignAskDto => ({
  ref,
  kind: ref.startsWith('D') ? 'decision' : 'question',
  number,
  text,
  options:
    ref === 'Q2'
      ? []
      : [
          { value: 'recommended', label: 'A card on Recordings' },
          { value: 'alternative:1', label: 'Only in Settings' },
        ],
  settledLabel: settled,
});

export const stubAsks: DesignAskDto[] = [
  ask('D4', 4, 'What happens to the steps someone skips?', null),
  ask('D5', 5, 'What does the first step show?', null),
  ask('Q2', 2, 'What should an admin see at the end that other people don’t?', null),
];

export function stubComment(over: Partial<DesignCommentDto> = {}): DesignCommentDto {
  return {
    id: REVIEW_PIN_ID,
    attachmentId: 'att-3',
    version: 3,
    anchor: anchor(),
    body: 'Can this say how long the step takes, in the same words as the card?',
    author: LONG_NAME,
    byAgent: false,
    createdLabel: '09:12',
    sent: false,
    resolved: null,
    replies: [],
    ...over,
  };
}

const reply = (id: string, body: string, author: string, label: string, byAgent = false) => ({
  id,
  body,
  author,
  byAgent,
  createdLabel: label,
  sent: false,
});

// The prototype's comments (design/screens/design-review.html): 1 and 2 from the start, 3 once threads open, 4 arrives too late
// for the batch that is sent. `inV4` is what v4 changes: the agent resolved 1 and 2, answered 3 with a question, and v4's page
// has no part for 2 and 4 (outdated, worked out in the viewer from the frame's `pins` report, not stored).
const c1 = (sent = false): DesignCommentDto =>
  stubComment({
    id: 'c1',
    anchor: anchor({ selector: '#shot-card', name: 'Finish setting up card', quote: '' }),
    body: 'The × on this card closes it for good. Can it ask first, or can people get it back from Settings?',
    author: 'Mei Tanaka',
    createdLabel: '09:41',
    sent,
    replies: [
      reply(
        'r0',
        'Back from Settings › About works for me. That row is already there.',
        'Tom Reyes',
        '09:48',
      ),
    ],
  });
const c2 = (sent = false): DesignCommentDto =>
  stubComment({
    id: 'c2',
    anchor: anchor({ quote: LONG_QUOTE, selector: '#two-min', name: 'x'.repeat(200) }),
    body: 'Where does this come from? I’d drop it unless we’ve timed it. '.repeat(4),
    author: 'Tom Reyes',
    createdLabel: '09:52',
    sent,
  });
const c3 = (sent = false): DesignCommentDto =>
  stubComment({
    id: 'c3',
    anchor: anchor({
      selector: '#cost-settings',
      name: 'Cost: most people won’t open Settings…',
      quote: '',
    }),
    body: 'Say which steps. “Clean-up and speaker names” is what people would miss.',
    author: LONG_NAME,
    createdLabel: '10:06',
    sent,
  });
const c4 = (): DesignCommentDto =>
  stubComment({
    id: 'c4',
    anchor: anchor({
      selector: '#lede-2',
      name: 'These choices change what they see first…',
      quote: 'These choices change what they see first',
    }),
    body: 'Say which choice does which. D5 is what they see first.',
    author: 'Mei Tanaka',
    createdLabel: '10:20',
    sent: false,
  });

/** Comment ids the v4 page has no part for: the viewer lists them as outdated once the frame's `pins` report names them. */
export const V4_MISSING_IDS = ['c4'];

const agentResolved = (n: number) => ({
  by: 'Claude Code',
  byAgent: true,
  inVersion: 4,
  label: `${String(n * 10)}m ago`,
});

const idleAgent = (over: Partial<DesignAgentDto> = {}): DesignAgentDto => ({
  state: 'none',
  detail: null,
  nextBatch: [],
  olderOpen: [],
  batches: [],
  ...over,
});

const answered = (sent = false): DesignAnswerDto => ({
  id: 'a1',
  question: 'D4',
  value: 'recommended',
  label: 'A card on Recordings',
  recordedAs: 'decision',
  author: 'Priya Shah',
  createdLabel: '10:09',
  sent,
});

const batch = {
  id: 'b1',
  version: 3,
  sentBy: 'Priya Shah',
  sentLabel: '3m ago',
  state: 'working' as const,
  detail: null,
  returnedVersion: null,
  answers: 1,
  comments: 3,
};

function base(version = 3): DesignReviewDto {
  return {
    feature: {
      id: 'f1',
      key: REVIEW_ITEM,
      title: 'Phone: first-run setup wizard and grouped Settings',
    },
    design: {
      name: REVIEW_DESIGN,
      attachmentId: `att-${String(version)}`,
      version,
      versions: version,
      uploadedLabel: version === 3 ? '09:30' : '10:31',
      uploadedBy: LONG_NAME,
    },
    asks: stubAsks,
    answers: [],
    comments: [c1(), c2()],
    agent: idleAgent(),
    agentName: 'Claude Code',
  };
}

// Everything sent to the agent in a batch (the prototype's `sent` states): answer and comments 1 to 3 went, 4 came too late.
const sentBase = (version = 3): DesignReviewDto => ({
  ...base(version),
  answers: [answered(true)],
  comments: [c1(true), c2(true), c3(true), c4()],
});

// The prototype's v4: comments 1 and 2 resolved by the agent, 3 answered with a question back, 2 and 4 outdated.
const v4Read = (): DesignReviewDto => {
  const read = sentBase(4);
  const [one, two, three, four] = read.comments;
  return {
    ...read,
    comments: [
      {
        ...one,
        resolved: agentResolved(1),
        replies: [
          ...one.replies,
          reply(
            'r1',
            'Closing the card now asks first, and Settings › About has “Show setup again”. The option text says so.',
            'Claude Code',
            '10:31',
            true,
          ),
        ],
      },
      {
        ...two,
        resolved: agentResolved(2),
        replies: [reply('r2', 'Removed. Nobody has timed it.', 'Claude Code', '10:31', true)],
      },
      {
        ...three,
        replies: [
          reply(
            'r3',
            'It already names those two, so I left the line as it is. Which other steps did you mean?',
            'Claude Code',
            '10:31',
            true,
          ),
        ],
      },
      four,
    ],
    agent: idleAgent({ state: 'waiting' }),
  };
};

export const reviewStates: Record<ReviewStateName, () => DesignReviewDto> = {
  // A pick and a choice are client state (a frame message, a pending answer): their server data is the rest read.
  rest: () => base(),
  choice: () => base(),
  pick: () => base(),
  threads: () => ({ ...base(), comments: [c1(), c2(), c3()] }),
  send: () => ({
    ...base(),
    answers: [answered()],
    comments: [c1(), c2(), c3()],
    agent: idleAgent({ state: 'none', nextBatch: ['a1', 'c1', 'c2', 'c3'] }),
  }),
  working: () => ({
    ...sentBase(),
    // Comment 4 came after the batch left: it waits for the next one.
    agent: idleAgent({ state: 'working', nextBatch: ['c4'], batches: [batch] }),
  }),
  refused: () => ({
    ...base(),
    answers: [answered()],
    comments: [c1(), c2(), c3()],
    agent: idleAgent({ state: 'refused', detail: 'The relay only acts for people it allows.' }),
  }),
  // The first read of `ready` is v3 with the agent done; the read after the change event is v4 (see readReads).
  ready: () => ({ ...sentBase(), agent: idleAgent({ state: 'waiting', nextBatch: ['c4'] }) }),
  v4: v4Read,
  none: () => ({ ...base(), agent: null }),
};

/** The reads a state answers in turn (the last repeats): `ready` is v3, then v4 once the version event refetches. */
const readReads = (state: ReviewStateName): DesignReviewDto[] =>
  state === 'ready' ? [reviewStates.ready(), v4Read()] : [reviewStates[state]()];

/** `page.replace(from, to)` that throws when `from` is not in the page, so a fixture change fails loudly instead of doing nothing. */
export function replaceInPage(page: string, from: string, to: string): string {
  if (!page.includes(from)) throw new Error(`The fixture page has no "${from}" to replace.`);
  return page.replace(from, to);
}

/** The page the frame serves: sends `ready`, and a `picked` (its rect far outside the frame) or a `pin` on a button; logs what the parent sends. */
export const FIXTURE_PAGE = `<!doctype html><html><body style="font-family:sans-serif">
<h1 id="title">Fixture design</h1>
<button id="send-picked" type="button">picked</button>
<button id="send-pin" type="button">pin</button>
<pre id="log"></pre>
<script>
const post = (m) => parent.postMessage({ sl: 1, ...m }, '*');
document.getElementById('send-picked').onclick = () => post({ type: 'picked', anchor: { selector: '#title', name: null, textStart: null, textEnd: null, quote: 'Fixture design', snippet: '<h1>Fixture design</h1>' }, rect: { x: 99999, y: 99999, w: 50, h: 20 } });
document.getElementById('send-pin').onclick = () => post({ type: 'pin', id: '${REVIEW_PIN_ID}' });
// Like the real bridge: a track is answered with the part's rect (null when the page has no such part), pins with the ids it has no part for.
const RECT = { x: 99999, y: 99999, w: 50, h: 20 };
const MISSING = [];
addEventListener('message', (e) => { if (e.source === parent && e.data && e.data.type === 'track' && e.data.key) post({ type: 'rect', key: e.data.key, rect: RECT, vh: 600 }); if (e.source === parent && e.data && e.data.type === 'pins') post({ type: 'pins', found: [], missing: MISSING }); });
addEventListener('message', (e) => { if (e.source !== parent || !e.data || e.data.sl !== 1) return; document.getElementById('log').textContent += JSON.stringify(e.data) + '\\n'; });
post({ type: 'ready' });
</script></body></html>`;

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

/** Counts of what the page asked for, for assertions. */
export interface ReviewCalls {
  reads: number;
  frames: { reopen: boolean }[];
  writes: string[];
}

/** Stubs the shell (design review on), the Feature's mock-ups, the review read for `state`, the frame and the writes. */
export async function stubReview(
  page: Page,
  state: ReviewStateName = 'rest',
  options: { review?: DesignReviewDto; framePage?: string } = {},
): Promise<ReviewCalls> {
  const calls: ReviewCalls = { reads: 0, frames: [], writes: [] };
  await stubShell(page, reviewOnShell);
  const mockups: FeatureMockupsDto = {
    id: 'f1',
    key: REVIEW_ITEM,
    title: 'Phone: first-run setup wizard and grouped Settings',
    state: { id: 's1', name: 'New', category: 'proposed' },
    label: 'proposed',
    pages: [
      {
        id: 'att-3',
        name: REVIEW_DESIGN,
        sizeBytes: 1200,
        design: true,
        openComments: 2,
        screenMockup: false,
        version: null,
        toAnswer: 0,
      },
      {
        id: 'att-9',
        name: 'plain.html',
        sizeBytes: 10,
        design: false,
        openComments: 0,
        screenMockup: true,
        version: null,
        toAnswer: 0,
      },
    ],
    screens: [],
    lastAddedLabel: '17 Dec',
    demo: null,
  };
  await page.route(`**/api/projects/${REVIEW_PROJECT}/design/mockups/${REVIEW_ITEM}`, (route) =>
    route.fulfill(json(mockups)),
  );
  await page.route(
    `**/api/projects/${REVIEW_PROJECT}/design/mockups/${REVIEW_ITEM}/frame`,
    (route) => route.fulfill(json({ baseUrl: '/api/mockups/tok/' })),
  );
  await page.route(
    (url) => url.pathname === `/api/projects/${REVIEW_PROJECT}/design/reviews/${REVIEW_ITEM}`,
    (route) => {
      calls.reads += 1;
      const reads = options.review === undefined ? readReads(state) : [options.review];
      return route.fulfill(json(reads[Math.min(calls.reads, reads.length) - 1]));
    },
  );
  await page.route(
    (url) => url.pathname === `/api/projects/${REVIEW_PROJECT}/design/reviews/${REVIEW_ITEM}/frame`,
    (route) => {
      calls.frames.push({
        reopen: new URL(route.request().url()).searchParams.get('reopen') === 'true',
      });
      return route.fulfill(json({ baseUrl: REVIEW_FRAME_BASE }));
    },
  );
  await page.route(`**${REVIEW_FRAME_BASE}**`, (route) =>
    route.fulfill({
      status: 200,
      contentType: 'text/html',
      body: options.framePage ?? FIXTURE_PAGE,
    }),
  );
  // The mark a Feature's HTML attachment carries (useSetDesignMark): answers with the attachment, marked as a design.
  await page.route('**/api/attachments/*/design', (route) => {
    const path = new URL(route.request().url()).pathname;
    calls.writes.push(path);
    const body: unknown = route.request().postDataJSON();
    const design =
      typeof body === 'object' && body !== null && 'design' in body && body.design === true;
    return route.fulfill(
      json({
        id: path.split('/')[3],
        workItemId: 'f1',
        name: REVIEW_DESIGN,
        contentType: 'text/html',
        sizeBytes: 1200,
        uploadedBy: null,
        createdAt: '2026-12-19T09:30:00Z',
        createdLabel: '09:30',
        downloadUrl: '/api/attachments/att-3/content',
        kind: 'file',
        replacedCount: 0,
        agentName: null,
        via: null,
        youTube: null,
        screenMockup: false,
        design,
      }),
    );
  });
  await page.route('**/api/work-items/*/design/**', (route) => {
    const path = new URL(route.request().url()).pathname;
    calls.writes.push(path);
    if (path.endsWith('/answers')) return route.fulfill(json(answered()));
    if (path.endsWith('/batches'))
      return route.fulfill(
        json({
          id: 'b2',
          version: 3,
          sentBy: 'Priya Shah',
          sentLabel: 'just now',
          state: 'sending',
          detail: null,
          returnedVersion: null,
          answers: 1,
          comments: 2,
        }),
      );
    if (path.endsWith('/session/end')) return route.fulfill({ status: 204 });
    return route.fulfill(json(stubComment()));
  });
  return calls;
}

/** The route that opens the design in the viewer. */
export const reviewRoute = (file = REVIEW_DESIGN, extra = '') =>
  `/p/SHIP/design/mockups/${REVIEW_ITEM}?file=${encodeURIComponent(file)}${extra}`;
