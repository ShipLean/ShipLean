// Pairing tests for page-shot-sheet.mjs (SHIP-2452). Run with: node --test scripts/page-shot-sheet.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  diffPixels,
  findRetakes,
  groupSpecs,
  matchMockups,
  pairShots,
  parseShot,
  renderRetakesHtml,
} from './page-shot-sheet.mjs';

/** An image of one row per string, one pixel per character: '#' black, '.' white. */
function image(...lines) {
  const data = lines.flatMap((line) =>
    [...line].flatMap((c) => (c === '#' ? [0, 0, 0, 255] : [255, 255, 255, 255])),
  );
  return { width: lines[0].length, height: lines.length, data };
}

/** Where the diff is red, as the same kind of rows: 'x' differs, ' ' is the same. */
function redPixels({ width, height, data }) {
  return Array.from({ length: height }, (_, y) =>
    Array.from({ length: width }, (_, x) => {
      const i = (y * width + x) * 4;
      return data[i] === 255 && data[i + 1] === 0 ? 'x' : ' ';
    }).join(''),
  );
}

test('parseShot_WhenThemedBaseline_ShouldSplitShotAndTheme', () => {
  assert.deepEqual(parseShot('settings-demos-yt-off-dark-linux.png'), {
    shot: 'settings-demos-yt-off',
    theme: 'dark',
  });
  assert.equal(parseShot('settings-demos-linux.png'), null);
});

test('parseShot_WhenSizeFollowsTheme_ShouldKeepSizeInShotName', () => {
  assert.deepEqual(parseShot('meeting-header-dark-390-linux.png'), {
    shot: 'meeting-header-390',
    theme: 'dark',
  });
});

test('pairShots_WhenLightAndDarkBaselines_ShouldPairThemOnOneRow', () => {
  const { rows, missing } = pairShots(
    ['settings-demos-dark-linux.png', 'settings-demos-light-linux.png'],
    null,
  );
  assert.deepEqual(rows, [
    {
      shot: 'settings-demos',
      desktop: { light: 'settings-demos-light-linux.png', dark: 'settings-demos-dark-linux.png' },
      phone: null,
    },
  ]);
  assert.deepEqual(missing, []);
});

test('pairShots_WhenPhoneTwinHasTheShot_ShouldPutDesktopAndPhoneOnOneRow', () => {
  const { rows, missing } = pairShots(
    [
      'sprint-demo-light-linux.png',
      'sprint-demo-dark-linux.png',
      'settings-demos-light-linux.png',
      'settings-demos-dark-linux.png',
    ],
    ['sprint-demo-light-linux.png', 'sprint-demo-dark-linux.png'],
  );
  const sprintDemo = rows.find((r) => r.shot === 'sprint-demo');
  assert.deepEqual(sprintDemo.phone, {
    light: 'sprint-demo-light-linux.png',
    dark: 'sprint-demo-dark-linux.png',
  });
  assert.deepEqual(sprintDemo.desktop, sprintDemo.phone);
  // A desktop shot with no phone version is not missing: most desktop shots have none.
  assert.equal(rows.find((r) => r.shot === 'settings-demos').phone, null);
  assert.deepEqual(missing, []);
});

test('pairShots_WhenShotHasNoDarkTwin_ShouldListItAsMissing', () => {
  const { rows, missing } = pairShots(
    ['settings-demos-logo-light-linux.png'],
    ['sprint-demo-dark-linux.png'],
  );
  assert.deepEqual(rows.find((r) => r.shot === 'settings-demos-logo').desktop, {
    light: 'settings-demos-logo-light-linux.png',
    dark: null,
  });
  assert.deepEqual(missing, ['settings-demos-logo dark', 'sprint-demo phone light']);
});

test('pairShots_WhenFileIsNotAThemedShot_ShouldReportItAsOther', () => {
  const { rows, other } = pairShots(['odd.png'], null);
  assert.deepEqual(rows, []);
  assert.deepEqual(other, ['odd.png']);
});

test('groupSpecs_WhenSpecAndPhoneTwinGiven_ShouldMakeOneGroup', () => {
  const existing = new Set([
    'src/pages/screenshots/demos.spec.tsx',
    'src/pages/screenshots/demos.phone.spec.tsx',
    'src/pages/screenshots/capacity.phone.spec.tsx',
  ]);
  const groups = groupSpecs(
    [
      'src/pages/screenshots/demos.spec.tsx',
      'src/pages/screenshots/demos.phone.spec.tsx',
      'src/pages/screenshots/capacity.phone.spec.tsx',
    ],
    (p) => existing.has(p),
  );
  assert.deepEqual(groups, [
    {
      base: 'src/pages/screenshots/demos',
      desktop: 'src/pages/screenshots/demos.spec.tsx',
      phone: 'src/pages/screenshots/demos.phone.spec.tsx',
    },
    {
      base: 'src/pages/screenshots/capacity',
      desktop: null,
      phone: 'src/pages/screenshots/capacity.phone.spec.tsx',
    },
  ]);
});

test('matchMockups_WhenNamedAfterAShot_ShouldGoOnThatRow', () => {
  const { byShot, unmatched } = matchMockups(
    ['../../design/screens/sprint-demo.light.png', '../../design/screens/elsewhere.light.png'],
    ['sprint-demo'],
  );
  assert.deepEqual(byShot.get('sprint-demo'), {
    light: '../../design/screens/sprint-demo.light.png',
  });
  assert.deepEqual(unmatched, ['../../design/screens/elsewhere.light.png']);
});

test('findRetakes_WhenBaselinesDiffer_ShouldLeaveOutTheUnchangedOne', () => {
  const before = { 'a.png': 'old', 'gone.png': 'old', 'same.png': 'same' };
  const after = { 'a.png': 'new', 'added.png': 'new', 'same.png': 'same' };
  assert.deepEqual(
    findRetakes(Object.keys(before), Object.keys(after), (f) => before[f] === after[f]),
    [
      { file: 'a.png', kind: 'retaken' },
      { file: 'added.png', kind: 'new' },
      { file: 'gone.png', kind: 'deleted' },
    ],
  );
});

test('findRetakes_WhenNothingChanged_ShouldBeEmpty', () => {
  assert.deepEqual(
    findRetakes(['same.png'], ['same.png'], () => true),
    [],
  );
});

test('diffPixels_WhenOnePixelChanged_ShouldMarkOnlyThatPixel', () => {
  const diff = diffPixels(image('...', '...'), image('...', '.#.'));
  assert.deepEqual(redPixels(diff), ['   ', ' x ']);
  assert.equal(diff.changed, 1);
  assert.deepEqual(diff.box, { left: 1, top: 1, right: 1, bottom: 1 });
});

test('diffPixels_WhenPixelsAreTheSame_ShouldMarkNone', () => {
  const diff = diffPixels(image('.#'), image('.#'));
  assert.deepEqual(redPixels(diff), ['  ']);
  assert.equal(diff.changed, 0);
  assert.equal(diff.box, null);
});

test('diffPixels_WhenSizesDiffer_ShouldCoverBothAndMarkWhatOnlyOneHas', () => {
  const diff = diffPixels(image('...'), image('..', '..'));
  assert.equal(diff.width, 3);
  assert.equal(diff.height, 2);
  // The bottom right corner is in neither image, so it does not differ.
  assert.deepEqual(redPixels(diff), ['  x', 'xx ']);
  assert.equal(diff.changed, 3);
});

test('renderRetakesHtml_WhenShotIsRetaken_ShouldShowThreeImagesInItsRow', () => {
  const html = renderRetakesHtml('demos.spec.tsx', [
    {
      label: 'demos-light-linux.png',
      note: '1 px differ',
      width: 480,
      before: { src: 'b.png', width: 480 },
      after: { src: 'a.png', width: 480 },
      diff: { src: 'd.png', width: 480 },
    },
  ]);
  const [row] = html.match(/<section>.*?<\/section>/gs);
  assert.match(row, /demos-light-linux\.png/);
  assert.deepEqual(
    [...row.matchAll(/<img src="([^"]+)"/g)].map((m) => m[1]),
    ['b.png', 'a.png', 'd.png'],
  );
});

test('renderRetakesHtml_WhenShotIsNewOrDeleted_ShouldSayWhichSideIsMissing', () => {
  const shot = { src: 'x.png', width: 480 };
  const html = renderRetakesHtml('demos.spec.tsx', [
    { label: 'new.png', note: 'new', width: 480, before: null, after: shot, diff: null },
    { label: 'old.png', note: 'gone', width: 480, before: shot, after: null, diff: null },
  ]);
  const [added, deleted] = html.match(/<section>.*?<\/section>/gs);
  assert.equal(added.match(/<img /g).length, 1);
  assert.match(added, /no old baseline/);
  assert.equal(deleted.match(/<img /g).length, 1);
  assert.match(deleted, /deleted/);
});
