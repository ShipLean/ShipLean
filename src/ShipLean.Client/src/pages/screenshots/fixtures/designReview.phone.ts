import { FIXTURE_PAGE, replaceInPage } from '../../../features/designReview/ct/stubReview';

// The pages the review frame serves in the phone shots: the fixture page with the prototype's heading and a button that
// sends the frame message a person's tap on the design would (a choice for D4). The buttons and the log are for the
// frame messages only: hidden, and clicked in the spec with element.click().
const withChoice = replaceInPage(
  replaceInPage(
    FIXTURE_PAGE,
    "document.getElementById('send-pin')",
    "document.getElementById('send-choice').onclick = () => post({ type: 'choice', q: 'D4', value: 'recommended', label: 'A card on Recordings' });\ndocument.getElementById('send-pin')",
  ),
  '<button id="send-picked" type="button">picked</button>',
  '<button id="send-picked" type="button">picked</button><button id="send-choice" type="button">choice</button>',
);

const COST_TEXT = 'Cost: takes space above the first recordings until it’s done or closed.';

const pickedAnchor = JSON.stringify({
  selector: '#cost-card',
  name: COST_TEXT,
  textStart: null,
  textEnd: null,
  quote: '',
  snippet: `<p id="cost-card">${COST_TEXT}</p>`,
});

// A few rows and labels like the prototype's, with dark styles for the dark shots.
const body = `<style>
body{margin:0;padding:16px;background:#fff;color:#1b1f23}
.muted{color:#5d6670;font-size:13px}.row{border:1px solid #d6dbe0;border-radius:10px;padding:10px 12px;margin:8px 0}
@media (prefers-color-scheme: dark){body{background:#14171a;color:#e6e8ea}.row{border-color:#2d333a}.muted{color:#9aa4ad}}
</style>
<p class="muted">First run &middot; three choices</p>
<h1 id="title">First-run setup: three things to settle</h1>
<div class="row"><b>D4</b> What happens to the steps someone skips?<div class="muted">A card on Recordings, or a step in the tour</div></div>
<div class="row"><b>D5</b> What does the first step show?<div class="muted">Recordings, or the setup list</div></div>
<div class="row" id="skipped"><b>Skipped steps</b><div class="muted">Clean-up and speaker names</div></div>
<p id="cost-card" class="row">${COST_TEXT}</p>`;

const pickedFrom = /anchor: \{ selector: '#title'.*?\}, rect/.exec(FIXTURE_PAGE)?.[0];
if (pickedFrom === undefined) throw new Error('the fixture page has no #title anchor to swap');

export const designReviewPhonePage = replaceInPage(
  replaceInPage(
    replaceInPage(
      replaceInPage(withChoice, '<pre id="log">', '<pre id="log" hidden>'),
      '<h1 id="title">Fixture design</h1>',
      body,
    ),
    pickedFrom,
    `anchor: ${pickedAnchor}, rect`,
  ),
  '<!doctype html><html>',
  '<!doctype html><html><head><meta charset="utf-8"></head>',
).replaceAll('<button ', '<button hidden ');

// Only c4: c2 is resolved in v4, and the frame reports pins for open comments only, so it can never be missing.
const V4_MISSING = ['c4'];

/** v4's page has no part for the comments the review names outdated. */
export const designReviewV4Page = replaceInPage(
  designReviewPhonePage,
  'const MISSING = [];',
  `const MISSING = ${JSON.stringify(V4_MISSING)};`,
);
