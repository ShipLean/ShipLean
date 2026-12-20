import { FIXTURE_PAGE, replaceInPage } from '../ct/stubReview';

// The fixture page plus buttons that report a scroll to 420 and pick D4. Like the real bridge it answers `track` with a rect (`rect`
// below, null when the part is gone) and `pins` with the comments it has no part for: c4 is the one v4 lost.
export const gatePage = (rect: string) =>
  replaceInPage(
    replaceInPage(
      replaceInPage(
        replaceInPage(
          FIXTURE_PAGE,
          '<pre id="log">',
          '<button id="send-scroll" type="button">scroll</button><button id="choose" type="button">choose</button><pre id="log">',
        ),
        'const RECT = { x: 99999, y: 99999, w: 50, h: 20 };',
        `const RECT = ${rect};`,
      ),
      'const MISSING = [];',
      "const MISSING = ['c4'];",
    ),
    "post({ type: 'ready' });",
    "document.getElementById('send-scroll').onclick = () => post({ type: 'scroll', y: 420 });\ndocument.getElementById('choose').onclick = () => post({ type: 'choice', q: 'D4', value: 'recommended', label: 'x' });\npost({ type: 'ready' });",
  );
