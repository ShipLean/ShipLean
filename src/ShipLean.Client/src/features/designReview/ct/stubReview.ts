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

const longComment = stubComment({
  id: 'c2',
  anchor: anchor({ quote: LONG_QUOTE, selector: '#skipped', name: 'x'.repeat(200) }),
  body: 'The quote above is the whole paragraph, and the card must cut it. '.repeat(6),
  replies: [
    {
      id: 'r1',
      body: 'Changed the wording in v4.',
      author: 'Claude',
      byAgent: true,
      createdLabel: '10:31',
      sent: true,
    },
  ],
});

const idleAgent = (over: Partial<DesignAgentDto> = {}): DesignAgentDto => ({
  state: 'none',
  detail: null,
  nextBatch: [],
  olderOpen: [],
  batches: [],
  ...over,
});

const answered: DesignAnswerDto = {
  id: 'a1',
  question: 'D4',
  value: 'recommended',
  label: 'A card on Recordings',
  recordedAs: 'decision',
  author: 'Priya Shah',
  createdLabel: '09:05',
  sent: false,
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
    comments: [stubComment(), longComment],
    agent: idleAgent(),
  };
}

export const reviewStates: Record<ReviewStateName, () => DesignReviewDto> = {
  rest: () => base(),
  choice: () => ({ ...base(), answers: [answered] }),
  pick: () => base(),
  threads: () => base(),
  send: () => ({
    ...base(),
    agent: idleAgent({ state: 'none', nextBatch: ['c1', 'c2', 'a1'] }),
    answers: [answered],
  }),
  working: () => ({
    ...base(),
    agent: idleAgent({
      state: 'working',
      batches: [
        {
          id: 'b1',
          version: 3,
          sentBy: 'Priya Shah',
          sentLabel: '09:40',
          state: 'working',
          detail: null,
          returnedVersion: null,
          items: 3,
        },
      ],
    }),
  }),
  refused: () => ({
    ...base(),
    agent: idleAgent({ state: 'refused', detail: 'The relay only acts for people it allows.' }),
  }),
  ready: () => ({ ...base(4), agent: idleAgent({ state: 'waiting' }) }),
  v4: () => ({ ...base(4), agent: idleAgent({ state: 'waiting' }) }),
  none: () => ({ ...base(), agent: null }),
};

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
    state: { id: 's1', name: 'New', category: 'proposed' } as FeatureMockupsDto['state'],
    label: 'proposed',
    pages: [
      { id: 'att-3', name: REVIEW_DESIGN, sizeBytes: 1200, design: true, openComments: 2 },
      { id: 'att-9', name: 'plain.html', sizeBytes: 10, design: false, openComments: 0 },
    ],
    screens: [],
    lastAddedLabel: '17 Dec',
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
      return route.fulfill(json(options.review ?? reviewStates[state]()));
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
  await page.route('**/api/work-items/*/design/**', (route) => {
    const path = new URL(route.request().url()).pathname;
    calls.writes.push(path);
    if (path.endsWith('/answers')) return route.fulfill(json(answered));
    if (path.endsWith('/batches'))
      return route.fulfill(
        json({
          id: 'b2',
          version: 3,
          sentBy: 'Priya Shah',
          sentLabel: '09:41',
          state: 'sending',
          detail: null,
          returnedVersion: null,
          items: 3,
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
