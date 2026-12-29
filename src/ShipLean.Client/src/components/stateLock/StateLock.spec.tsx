import type { StateLockDto, StateLockPhase } from '@shiplean/core/api/workItems';
import { expect, test } from '@playwright/experimental-ct-react';
import { componentTestIds as ids } from '../testIds';
import { StateLockBar } from './StateLockBar';
import { StateLockChip } from './StateLockChip';
import { StateLockIcon } from './StateLockIcon';
import { stateLockCardClass } from './stateLockText';

const lock: StateLockDto = {
  agentName: 'Claude',
  phase: 'working',
  since: '2026-01-05T14:02:00+00:00',
  sinceLabel: '14:02',
  moveLabel: 'New → Active',
  startedLabel: 'today 14:02',
  sessionId: null,
};
const longName = 'Release notes and changelog agent';

const phases: [StateLockPhase, string, string][] = [
  ['starting', 'Starting Claude', 'Starting Claude on this since 14:02.'],
  ['working', 'Claude is working', 'Claude is working on this since 14:02.'],
  ['waiting', 'Claude needs input', 'Claude needs input on this since 14:02.'],
  ['finishing', 'Claude is finishing', 'Claude is finishing this since 14:02.'],
];

test('StateLockChip_WhenEachPhase_ShouldSayIt', async ({ mount, page }) => {
  const chip = page.getByTestId(ids.stateLockChip);
  const component = await mount(
    <div>
      <StateLockChip lock={lock} />
      <StateLockBar lock={lock} />
    </div>,
  );
  for (const [phase, said, since] of phases) {
    await component.update(
      <div>
        <StateLockChip lock={{ ...lock, phase }} />
        <StateLockBar lock={{ ...lock, phase }} />
      </div>,
    );
    await expect(chip).toHaveText(said);
    await expect(chip).toHaveAttribute('data-phase', phase);
    await expect(page.getByTestId(ids.stateLockBar)).toHaveText(
      `${since} The state is locked until it is done.`,
    );
    const ring = chip.locator('.state-lock-ring');
    await expect(ring).toHaveCSS(
      'animation-name',
      phase === 'waiting' ? 'none' : 'state-lock-spin',
    );
  }
});

for (const width of [120, 232]) {
  test(`StateLockChip_WhenTheAgentNameIsLong_ShouldNotWidenItsParent at ${width}px`, async ({
    mount,
    page,
  }) => {
    const long = { ...lock, agentName: longName, phase: 'finishing' as const };
    await mount(
      <div>
        {/* As a card lays out its lines, and as a row does. */}
        <article data-testid="grid" className="grid gap-1 px-2" style={{ width }}>
          <span>Pay with saved card</span>
          <StateLockChip lock={long} />
        </article>
        <div data-testid="flex" className="flex items-center gap-1" style={{ width }}>
          <span className="flex-none">Active</span>
          <StateLockChip lock={long} />
        </div>
      </div>,
    );
    for (const id of ['grid', 'flex']) {
      const parent = page.getByTestId(id);
      const box = (await parent.boundingBox())!;
      const chip = (await parent.getByTestId(ids.stateLockChip).boundingBox())!;
      expect(box.width).toBe(width);
      expect(chip.x + chip.width).toBeLessThanOrEqual(box.x + box.width);
      expect(chip.height).toBe(18);
      expect(await parent.evaluate((el) => el.scrollWidth - el.clientWidth)).toBe(0);
    }
  });
}

test('StateLockChip_WhenFocused_ShouldShowTheTip', async ({ mount, page }) => {
  await mount(<StateLockChip lock={lock} />);
  const chip = page.getByTestId(ids.stateLockChip);
  const tip = page.getByTestId(ids.stateLockTip);
  await expect(tip).toHaveCount(0);

  await chip.focus();
  await expect(tip).toBeVisible();
  await expect(tip.locator('p')).toHaveText([
    'Claude is working on this',
    'Its state is locked until the agent is done. You can still edit everything else.',
    'Started by New → Active, today 14:02',
  ]);
  await expect(chip).toHaveAccessibleDescription(/Its state is locked/);
  await page.keyboard.press('Escape');
  await expect(tip).toHaveCount(0);

  await chip.hover();
  await expect(tip).toBeVisible();
  await page.mouse.move(600, 600);
  await expect(tip).toHaveCount(0);
});

test('StateLockChip_WhenTheTipHasALongName_ShouldKeepItWholeAndInTheWindow', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 768, height: 600 });
  await mount(
    <div style={{ marginLeft: 600, marginTop: 540 }}>
      <StateLockChip lock={{ ...lock, agentName: longName }} />
    </div>,
  );
  await page.getByTestId(ids.stateLockChip).focus();
  const tip = page.getByTestId(ids.stateLockTip);
  await expect(tip).toBeVisible();
  await expect(tip).toContainText(`${longName} is working on this`);
  const box = (await tip.boundingBox())!;
  expect(box.x + box.width).toBeLessThanOrEqual(768);
  expect(box.y + box.height).toBeLessThanOrEqual(600);
});

// A function and not a component: a spec can only mount JSX, not a component it declares.
const lockedCard = () => (
  <div style={{ width: 232, padding: 8 }}>
    <article data-testid="card" className={`paper paper-sheet border ${stateLockCardClass(lock)}`}>
      <StateLockIcon lock={lock} />
      <StateLockChip lock={lock} />
    </article>
  </div>
);

// What moves, and which properties each movement changes.
const movements = () =>
  document.getAnimations().map((animation) => ({
    name: (animation as CSSAnimation).animationName,
    properties: (animation.effect as KeyframeEffect)
      .getKeyframes()
      .flatMap((frame) => Object.keys(frame))
      .filter((key) => !['offset', 'computedOffset', 'easing', 'composite'].includes(key)),
  }));

test('StateLock_WhenMotionIsAllowed_ShouldAnimateOnlyTransformAndOpacity', async ({
  mount,
  page,
}) => {
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  await mount(lockedCard());
  await expect(page.getByTestId(ids.stateLockChip)).toBeVisible();
  const moving = await page.evaluate(movements);
  expect(moving.map((m) => m.name).sort()).toEqual(['state-lock-pulse', 'state-lock-spin']);
  expect([...new Set(moving.flatMap((m) => m.properties))].sort()).toEqual([
    'opacity',
    'transform',
  ]);
});

test('StateLock_WhenReducedMotion_ShouldNotAnimate', async ({ mount, page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await mount(lockedCard());
  await expect(page.getByTestId(ids.stateLockChip)).toBeVisible();
  await expect(page.getByTestId(ids.stateLockIcon)).toBeVisible();
  expect(await page.evaluate(movements)).toEqual([]);
  // The ring round the card stands still, and stays.
  const ring = await page.getByTestId('card').evaluate((el) => {
    const style = getComputedStyle(el, '::after');
    return { opacity: style.opacity, shadow: style.boxShadow };
  });
  expect(ring.opacity).toBe('1');
  expect(ring.shadow).toContain('0px 0px 0px 2px');
});

test('StateLock_WhenTheAgentWaits_ShouldNotPulse', async ({ mount, page }) => {
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  const waiting = { ...lock, phase: 'waiting' as const };
  await mount(
    <article data-testid="card" className={`border ${stateLockCardClass(waiting)}`}>
      <StateLockChip lock={waiting} />
    </article>,
  );
  await expect(page.getByTestId(ids.stateLockChip)).toBeVisible();
  expect(await page.evaluate(movements)).toEqual([]);
  expect(
    await page.getByTestId('card').evaluate((el) => getComputedStyle(el, '::after').content),
  ).toBe('none');
});
