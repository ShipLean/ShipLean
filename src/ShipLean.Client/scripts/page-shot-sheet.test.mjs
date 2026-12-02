// Pairing tests for page-shot-sheet.mjs (SHIP-2452). Run with: node --test scripts/page-shot-sheet.test.mjs
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { groupSpecs, matchMockups, pairShots, parseShot } from './page-shot-sheet.mjs';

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
