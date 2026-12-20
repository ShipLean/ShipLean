import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import type { Page } from 'playwright';
import type { DesignMockupFeatureDto, DesignMockupsDto } from '@shiplean/core/api/design';
import type { DesignCommentDto, DesignReviewDto } from '@shiplean/core/api/designReview';
import {
  REVIEW_DESIGN,
  REVIEW_ITEM,
  REVIEW_PROJECT,
  reviewStates,
  stubReview,
  type ReviewStateName,
} from '../../../features/designReview/ct/stubReview';
import { mockups } from '../../../features/feature/mockups/ct/stubMockups';
import { mockupFeatures } from './design';

// The design under review in the page shots (design/screens/design-assets/setup-choices.html, cut down to the parts the
// review states point at). It carries the three scripts the server injects before </body> (DesignReviewScript), so the
// frame behaves as in production. v4 drops the parts comments 2 and 4 pointed at, as the mock-up's v4 does.
// Playwright runs the spec in Node, from the client folder: the scripts are read from the server's embedded files.
const frameFile = (file: string) =>
  readFileSync(
    resolve(process.cwd(), '../ShipLean.WebApi/Features/DesignReview/Frame', file),
    'utf8',
  );
const script = `<script>(function () {\n'use strict';\n${['bridge.js', 'choices.js', 'annotate.js'].map(frameFile).join('\n')}\n})();</script>`;

// The name is the label (a click on a label is a choice, never a pick); the rest sits beside it, where a part can be picked.
const option = (question: string, value: string, name: string, cost: string, extra = '') =>
  `<div class="opt"><label class="lab"><input type="radio" name="${question}" value="${value}"><span class="n">${name}</span></label>${extra}<span class="cost">${cost}</span></div>`;

const form = (question: string, body: string) =>
  `<form data-lavish-question="${question}"><div class="opts">${body}</div><div class="go"><button type="submit">Use this answer</button><span class="state"></span></div></form>`;

export const designPage = (
  version: 3 | 4,
) => `<!doctype html><html lang="en"><head><meta charset="utf-8">
<style>
:root{--g:#faf7f2;--p:#fff;--e:#e8e1d6;--i:#1d1a17;--m:#6b635a;--s:#c8401e;--ok:#1c7a4d}
@media (prefers-color-scheme:dark){:root{--g:#151210;--p:#1e1a17;--e:#3d3530;--i:#f3eee7;--m:#a89f95;--s:#f0643f;--ok:#6fcf9b}}
*{box-sizing:border-box}html{background:var(--g)}body{margin:0;padding:26px 30px 120px;color:var(--i);font:14px/1.5 system-ui,sans-serif}
h1{margin:0 0 6px;font-size:23px}h2{margin:0;font-size:16px}p{margin:0}.lede{color:var(--m);max-width:620px}
section{margin-top:26px;display:grid;gap:12px}.q{display:flex;gap:10px;align-items:baseline}.b{font:700 11px/18px monospace;border:1px solid var(--e);border-radius:5px;padding:0 6px}
.opts{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px}.opt{display:grid;align-content:start;gap:8px;padding:14px;background:var(--p);border:1px solid var(--e);border-radius:10px;}
input[type=radio]{width:16px;height:16px;margin:0}.lab{display:flex;align-items:center;gap:8px;cursor:pointer}.opt:has(:checked){border-color:var(--s)}.n{font-weight:700}.cost{color:var(--m)}.card{border:1px solid var(--e);border-radius:8px;padding:8px 10px;background:var(--g)}
.go{display:flex;align-items:center;gap:12px;min-height:34px}.go button{border:0;border-radius:8px;background:var(--s);color:#fff;font:600 13px/1 system-ui;padding:10px 15px}
.ph{display:grid;gap:5px;width:230px;padding:10px;border:3px solid var(--i);border-radius:18px;background:var(--p);font-size:11px}.row{display:grid;border:1px solid var(--e);border-radius:6px;padding:4px 7px;font-weight:600}small{color:var(--m);font-weight:400;display:block}.txt{width:100%;border:1px solid var(--e);border-radius:8px;background:var(--p);color:inherit;font:inherit;padding:9px 11px}
</style></head><body>
<h1 id="title">First-run setup: three things to settle</h1>
<p class="lede" id="lede">A new person signs in on their phone and walks through five short steps. Every step can be skipped. ${version === 3 ? '<span id="lede-2">These choices change what they see first and what happens to the steps they skip.</span>' : 'The choices below settle what they see first.'}</p>
<section id="skipped"><div class="q"><span class="b">D4</span><h2 id="skipped-h">What happens to the steps someone skips?</h2></div>
${form(
  'D4',
  option(
    'D4',
    'recommended',
    'A card on Recordings',
    'Skipped steps wait on a card where people already look.<br><span id="cost-card">Cost: takes space above the first recordings until it’s done or closed.</span>',
    `<span class="ph"><b>Recordings</b><span class="card" id="shot-card"><b>Finish setting up</b><small>Optional · ${version === 3 ? '<span id="two-min">about 2 minutes each</span>' : 'quick to finish'}</small></span><span class="row">Clean-up<small>Tidy transcripts after upload</small></span><span class="row">Speakers and your voice<small>So your name goes on your lines</small></span><span class="row">Vocabulary<small>Names and terms you use</small></span><span class="row">Quick start<small>Record from the lock screen</small></span></span>`,
  ) +
    option(
      'D4',
      'alternative:1',
      'Only in Settings',
      '<span id="cost-settings">Cost: most people won’t open Settings, so the steps are lost.</span>',
    ),
)}
</section>
<section id="first"><div class="q"><span class="b">D5</span><h2>What does the first step show?</h2></div>
${form('D5', option('D5', 'recommended', 'The language picker', 'Choose once, then it is out of the way.') + option('D5', 'alternative:1', 'The microphone check', 'People know it works before they start.'))}</section>
<section id="admin"><div class="q"><span class="b">Q2</span><h2>What should an admin see at the end that other people don’t?</h2></div>
<form data-lavish-question="Q2"><input class="txt" type="text" name="t" placeholder="Your answer" aria-label="Your answer"><div class="go"><button type="submit">Use this answer</button><span class="state"></span></div></form></section>
${script}</body></html>`;

const designChip = (id: string, name: string, openComments: number, toAnswer: number) => ({
  id,
  name,
  openComments,
  toAnswer,
});

/** Design › Mock-ups with design review on: three rows carry design chips as the mock-up's list draws them. */
const withChips = (
  feature: DesignMockupFeatureDto,
  designs: DesignMockupFeatureDto['designs'],
): DesignMockupFeatureDto => ({ ...feature, designs, designCount: designs?.length ?? 0 });

const [first, second, third, ...rest] = mockupFeatures;
export const reviewMockupsList: DesignMockupsDto = {
  features: [
    withChips(first!, [designChip('d1', 'setup-choices.html', 3, 2)]),
    withChips(second!, [
      designChip('d2', 'language-picker.html', 0, 1),
      designChip('d3', 'model-download.html', 1, 0),
    ]),
    withChips(third!, []),
    ...rest.map((feature) => withChips(feature, [])),
  ],
  counts: { all: 20, proposed: 2, inProgress: 1, shipped: 16, dropped: 1 },
};

// The mock-up's comments anchor to parts of the page above: the stub's anchors name text the page does not have (an offset past the
// part's text, a 500-character stub quote), so pins 1 and 2 would not resolve. Each is cut to the part and quote the page really has.
const C4_QUOTE =
  'These choices change what they see first and what happens to the steps they skip.';
const pageAnchors: Record<string, Partial<DesignCommentDto['anchor']>> = {
  c1: {
    selector: '#shot-card',
    textStart: null,
    textEnd: null,
    quote: '',
    snippet: '<span id="shot-card">Finish setting up</span>',
  },
  c2: {
    selector: '#two-min',
    name: 'about 2 minutes each',
    textStart: 0,
    textEnd: 20,
    quote: 'about 2 minutes each',
    snippet: '<span id="two-min">about 2 minutes each</span>',
  },
  c3: { selector: '#cost-settings', textStart: null, textEnd: null, quote: '' },
  c4: {
    selector: '#lede-2',
    textStart: 0,
    textEnd: C4_QUOTE.length,
    quote: C4_QUOTE,
  },
};
const REFUSED_DETAIL =
  'agent-relay isn’t set up to act for Priya Shah. Ask whoever runs it to add Priya to RELAY_ALLOWED_USERS.';
const people: Record<string, string> = {
  'Mei Tanaka': 'Mei Lin',
  'Tom Reyes': 'Tom Okafor',
  Claude: 'Claude Code',
  'Priya Shah-Okonkwo-Ramanathan of the Platform Experience Group': 'Priya Shah',
};
const named = (author: string) => people[author] ?? author;
const onPage = (read: DesignReviewDto): DesignReviewDto => ({
  ...read,
  // The server settles an ask when its answer is confirmed (DesignAnswerCommands.ConfirmAsync).
  asks: read.asks.map((ask) =>
    read.answers.some((answer) => answer.question === ask.ref)
      ? { ...ask, settledLabel: read.answers.find((answer) => answer.question === ask.ref)!.label }
      : ask,
  ),
  design: { ...read.design, uploadedBy: named(read.design.uploadedBy ?? '') },
  comments: read.comments.map((comment) => ({
    ...comment,
    author: named(comment.author),
    replies: comment.replies.map((reply) => ({ ...reply, author: named(reply.author) })),
    body:
      comment.id === 'c2'
        ? 'Where does this come from? I’d drop it unless we’ve timed it.'
        : comment.body,
    anchor: { ...comment.anchor, ...pageAnchors[comment.id] },
  })),
});

/** `stubReview` with the page's own anchors, plus a second HTML page and nineteen screens on the Feature, so the header shows Pictures. */
export async function stubReviewShot(page: Page, state: ReviewStateName, framePage: string) {
  const reads = (state === 'ready' ? ['ready', 'v4'] : [state]) as ReviewStateName[];
  const calls = await stubReview(page, state, { framePage });
  let read = 0;
  await page.route(
    (url) => url.pathname === `/api/projects/${REVIEW_PROJECT}/design/reviews/${REVIEW_ITEM}`,
    (route) => {
      const body = onPage(reviewStates[reads[Math.min(read, reads.length - 1)]!]());
      if (state === 'refused' && body.agent !== null)
        body.agent = {
          ...body.agent,
          nextBatch: ['a1', 'c1', 'c2', 'c3'],
          detail: REFUSED_DETAIL,
        };
      read += 1;
      return route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(body),
      });
    },
  );
  await page.route(`**/api/projects/${REVIEW_PROJECT}/design/mockups/${REVIEW_ITEM}`, (route) => {
    const feature = mockups(19, 0);
    const pageOf = (id: string, name: string, design: boolean, openComments: number) => ({
      id,
      name,
      sizeBytes: 1200,
      design,
      openComments,
      screenMockup: false,
      version: null,
      toAnswer: 0,
    });
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        ...feature,
        id: 'f1',
        key: REVIEW_ITEM,
        title: 'Phone: first-run setup wizard and grouped Settings',
        pages: [
          pageOf('att-3', REVIEW_DESIGN, true, 3),
          pageOf('att-8', 'setup-wizard.html', false, 0),
        ],
      }),
    });
  });
  return calls;
}
