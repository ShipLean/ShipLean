import type { StateLockDto, StateLockPhase } from '@shiplean/core/api/workItems';
import { expect, test } from '@playwright/experimental-ct-react';
import { Sheet } from '../../touch/Sheet';
import { touchTestIds } from '../../touch/testIds';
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
  ['starting', 'Starting Claude', 'Starting Claude on this.'],
  ['working', 'Claude is working', 'Claude has been working on this since 14:02.'],
  ['waiting', 'Claude needs input', 'Claude needs input on this.'],
  ['finishing', 'Claude is finishing', 'Claude is finishing this.'],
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
      `${since} The state is locked until it is done. You can still edit everything else.`,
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

test('StateLockBar_WhenTheSessionCanBeOpened_ShouldOfferItAtTheRightEnd', async ({
  mount,
  page,
}) => {
  let opened = 0;
  const open = () => (opened += 1);
  const withSession = { ...lock, sessionId: 'b3a1c1de-0000-4000-8000-000000000001' };
  const component = await mount(
    <div>
      <StateLockBar lock={withSession} onOpenSession={open} />
    </div>,
  );
  const button = page.getByTestId(ids.stateLockOpenSession);
  await expect(button).toHaveText('Open the session');
  await expect(button).toHaveCSS('text-decoration-line', 'underline');
  const bar = (await page.getByTestId(ids.stateLockBar).boundingBox())!;
  const box = (await button.boundingBox())!;
  expect(bar.x + bar.width - (box.x + box.width)).toBe(16);
  await button.click();
  expect(opened).toBe(1);

  // No session yet: nothing to open.
  await component.update(
    <div>
      <StateLockBar lock={lock} onOpenSession={open} />
    </div>,
  );
  await expect(button).toHaveCount(0);
  // A screen with nowhere to send people offers nothing.
  await component.update(
    <div>
      <StateLockBar lock={withSession} />
    </div>,
  );
  await expect(button).toHaveCount(0);
});

test('StateLockChip_WhenInASheet_ShouldShowTheTipAboveIt', async ({ mount, page }) => {
  await mount(
    <Sheet open title="State" onClose={() => undefined}>
      <StateLockChip lock={lock} />
    </Sheet>,
  );
  await page.getByTestId(ids.stateLockChip).focus();
  const tip = page.getByTestId(ids.stateLockTip);
  await expect(tip).toBeVisible();
  await expect(page.getByTestId(touchTestIds.sheet)).toBeVisible();
  // The tooltip takes no pointer, so it is given one for this question: what is drawn on top where it sits?
  const onTop = await tip.evaluate((el) => {
    (el as HTMLElement).style.pointerEvents = 'auto';
    const box = el.getBoundingClientRect();
    return el.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
  });
  expect(onTop).toBe(true);
});

test('StateLockChip_WhenItsBoxScrolls_ShouldCloseTheTip', async ({ mount, page }) => {
  await mount(
    <div data-testid="scroller" style={{ height: 100, overflow: 'auto' }}>
      <StateLockChip lock={lock} />
      <div style={{ height: 600 }} />
    </div>,
  );
  await page.getByTestId(ids.stateLockChip).focus();
  await expect(page.getByTestId(ids.stateLockTip)).toBeVisible();
  await page.getByTestId('scroller').evaluate((el) => el.scrollBy(0, 50));
  await expect(page.getByTestId(ids.stateLockTip)).toHaveCount(0);
});

for (const draggable of [false, true]) {
  test(`StateLockChip_WhenADragStartsOnIt_ShouldCloseTheTip draggable=${draggable}`, async ({
    mount,
    page,
  }) => {
    await mount(
      <article draggable={draggable}>
        <StateLockChip lock={lock} />
      </article>,
    );
    const chip = page.getByTestId(ids.stateLockChip);
    const tip = page.getByTestId(ids.stateLockTip);
    const box = (await chip.boundingBox())!;
    const y = box.y + box.height / 2;
    await page.mouse.move(box.x + 20, y);
    await page.mouse.down();
    await expect(tip).toBeVisible();
    // Stays on the chip, so leaving it is not what closes the tooltip.
    await page.mouse.move(box.x + 60, y, { steps: 5 });
    await expect(tip).toHaveCount(0);
    await page.mouse.up();
  });
}

test('StateLockRing_WhenBesideTheIcon_ShouldHaveItsOwnSizeAndColour', async ({ mount, page }) => {
  await mount(
    <div>
      <StateLockIcon lock={lock} />
      <span data-testid="ring" className="state-lock-ring" />
      <span data-testid="waiting" data-phase="waiting" className="state-lock-ring" />
    </div>,
  );
  const ring = page.getByTestId('ring');
  // Its laid-out size: a spinning box has a wider bounding box.
  const size = await ring.evaluate((el: HTMLElement) => [el.offsetWidth, el.offsetHeight]);
  expect(size).toEqual([10, 10]);
  const icon = await page
    .getByTestId(ids.stateLockIcon)
    .evaluate((el) => getComputedStyle(el).color);
  await expect(ring).toHaveCSS('border-top-color', icon);
  await expect(ring).toHaveCSS('animation-name', 'state-lock-spin');
  const waiting = page.getByTestId('waiting');
  await expect(waiting).toHaveCSS('border-top-style', 'dotted');
  await expect(waiting).toHaveCSS('animation-name', 'none');
  await expect(waiting).not.toHaveCSS('border-top-color', icon);
});

test('StateLock_WhenALockedCardIsHovered_ShouldTakeTheHoverEdge', async ({ mount, page }) => {
  await mount(lockedCard());
  const card = page.getByTestId('card');
  const accent = await page.evaluate(() => {
    const probe = document.body.appendChild(document.createElement('i'));
    probe.style.color = 'var(--theme-accent)';
    return getComputedStyle(probe).color;
  });
  await expect(card).not.toHaveCSS('border-top-color', accent);
  await card.hover();
  await expect(card).toHaveCSS('border-top-color', accent);
});

// The contrast of each chip's text against what is painted behind it: the surface, then the chip's own tint.
const contrasts = (chips: Element[]) => {
  const pen = document.createElement('canvas').getContext('2d', { willReadFrequently: true })!;
  const paint = (...colours: string[]) => {
    for (const colour of colours) {
      pen.fillStyle = colour;
      pen.fillRect(0, 0, 1, 1);
    }
    const [r, g, b] = [...pen.getImageData(0, 0, 1, 1).data].map((value) => {
      const c = value / 255;
      return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * r! + 0.7152 * g! + 0.0722 * b!;
  };
  return chips.map((chip) => {
    const surface = getComputedStyle(chip.parentElement!).backgroundColor;
    const { backgroundColor, color } = getComputedStyle(chip);
    const [high, low] = [
      paint(surface, backgroundColor),
      paint(surface, backgroundColor, color),
    ].sort((a, b) => b - a);
    return Math.round(((high! + 0.05) / (low! + 0.05)) * 100) / 100;
  });
};

for (const theme of ['light', 'dark'] as const) {
  test(`StateLockChip_WhenOnAPanelOrABugCard_ShouldBeReadable ${theme}`, async ({
    mount,
    page,
  }) => {
    await page.emulateMedia({ colorScheme: theme });
    const waiting = { ...lock, phase: 'waiting' as const };
    await mount(
      <div>
        <div className="bg-panel">
          <StateLockChip lock={waiting} />
        </div>
        <div className="bg-panel">
          <StateLockChip lock={lock} />
        </div>
        <div className="paper paper-bug paper-sheet">
          <StateLockChip lock={waiting} />
        </div>
        <div className="paper paper-bug paper-sheet">
          <StateLockChip lock={lock} />
        </div>
      </div>,
    );
    const measured = await page.getByTestId(ids.stateLockChip).evaluateAll(contrasts);
    console.log(
      `${theme}: panel waiting ${measured[0]}, panel working ${measured[1]}, ` +
        `bug waiting ${measured[2]}, bug working ${measured[3]}`,
    );
    expect(measured).toHaveLength(4);
    for (const ratio of measured) expect(ratio).toBeGreaterThanOrEqual(4.5);
  });
}

test('StateLockIcon_WhenThereIsNoLock_ShouldDrawWithoutAPhase', async ({ mount, page }) => {
  await mount(
    <div>
      <StateLockIcon />
    </div>,
  );
  const icon = page.getByTestId(ids.stateLockIcon);
  await expect(icon).toBeVisible();
  await expect(icon).not.toHaveAttribute('data-phase');
});
