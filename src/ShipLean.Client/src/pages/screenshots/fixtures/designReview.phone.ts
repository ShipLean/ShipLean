import {
  FIXTURE_PAGE,
  V4_MISSING_IDS,
  replaceInPage,
} from '../../../features/designReview/ct/stubReview';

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

export const designReviewPhonePage = replaceInPage(
  replaceInPage(withChoice, '<pre id="log">', '<pre id="log" hidden>'),
  '<h1 id="title">Fixture design</h1>',
  '<h1 id="title">First-run setup: three things to settle</h1>',
).replaceAll('<button ', '<button hidden ');

/** v4's page has no part for the comments the review names outdated. */
export const designReviewV4Page = replaceInPage(
  designReviewPhonePage,
  'const MISSING = [];',
  `const MISSING = ${JSON.stringify(V4_MISSING_IDS)};`,
);
