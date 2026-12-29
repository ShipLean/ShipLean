import { expect, test } from '@playwright/experimental-ct-react';
import { StateMenu } from './StateMenu';
import { componentTestIds as ids } from './testIds';

const states = [
  { id: 'new', name: 'New', category: 'proposed' as const },
  { id: 'active', name: 'Active', category: 'inProgress' as const },
  { id: 'done', name: 'Done', category: 'completed' as const },
];

test('StateMenu_WhenStatePicked_ShouldCallOnSelect', async ({ mount, page }) => {
  const picked: string[] = [];
  await mount(
    <StateMenu
      states={states}
      currentId="new"
      onSelect={(id) => picked.push(id)}
      onClose={() => undefined}
    />,
  );
  await page.getByTestId(ids.stateMenuOption).nth(1).click();
  expect(picked).toEqual(['active']);
});

test('StateMenu_WhenArrowKeysUsed_ShouldMoveSelection', async ({ mount, page }) => {
  const picked: string[] = [];
  await mount(
    <StateMenu
      states={states}
      currentId="new"
      onSelect={(id) => picked.push(id)}
      onClose={() => undefined}
    />,
  );
  const options = page.getByTestId(ids.stateMenuOption);
  await expect(page.getByTestId(ids.stateMenu)).toBeFocused();
  await expect(options.nth(0)).toHaveAttribute('data-active', 'true');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  await expect(options.nth(2)).toHaveAttribute('data-active', 'true');
  await page.keyboard.press('ArrowUp');
  await expect(options.nth(1)).toHaveAttribute('data-active', 'true');
  await page.keyboard.press('Enter');
  expect(picked).toEqual(['active']);
});

test('StateMenu_WhenEscPressed_ShouldClose', async ({ mount, page }) => {
  let closed = 0;
  await mount(
    <StateMenu states={states} onSelect={() => undefined} onClose={() => (closed += 1)} />,
  );
  await expect(page.getByTestId(ids.stateMenu)).toBeFocused();
  await page.keyboard.press('Escape');
  expect(closed).toBe(1);
});

test('StateMenu_WhenShown_ShouldNotShowTheRawCategory', async ({ mount, page }) => {
  await mount(<StateMenu states={states} onSelect={() => undefined} onClose={() => undefined} />);
  await expect(page.getByTestId(ids.stateMenuOption).nth(1)).toContainText('In progress');
  await expect(page.getByTestId(ids.stateMenu)).not.toContainText('inProgress');
});

test('StateMenu_WhenLocked_ShouldShowTheNoteAndIgnoreAPick', async ({ mount, page }) => {
  const picked: string[] = [];
  let closed = 0;
  const note =
    'Locked while Release notes and changelog agent works. Stop the agent to move it yourself.';
  await mount(
    <StateMenu
      states={states}
      currentId="active"
      lockedNote={note}
      onSelect={(id) => picked.push(id)}
      onClose={() => (closed += 1)}
    />,
  );
  const menu = page.getByTestId(ids.stateMenu);
  const shown = menu.getByTestId(ids.stateMenuLockedNote);
  await expect(shown).toHaveText(note);
  await expect(menu).toHaveAccessibleDescription(note);
  await expect(menu).toHaveCSS('width', '268px');
  const options = menu.getByTestId(ids.stateMenuOption);
  await expect(options).toHaveCount(3);
  for (const option of await options.all()) {
    await expect(option).toHaveAttribute('aria-disabled', 'true');
  }
  expect((await shown.boundingBox())!.y).toBeLessThan((await options.nth(0).boundingBox())!.y);

  // Playwright's own click waits for an enabled element, so the click is forced as a person's would land.
  await options.nth(2).click({ force: true });
  await expect(menu).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(options.nth(2)).toHaveAttribute('data-active', 'true');
  await page.keyboard.press('Enter');
  await page.keyboard.press(' ');
  await page.keyboard.press('Escape');
  expect(picked).toEqual([]);
  expect(closed).toBe(1);
});

test('StateMenu_WhenLockedWithALongName_ShouldKeepEveryRowOnOneLine', async ({ mount, page }) => {
  const long = [
    ...states,
    { id: 'wait', name: 'Waiting for customer feedback', category: 'inProgress' as const },
  ];
  await mount(
    // As FieldMenu's panel holds it.
    <div data-testid="panel" style={{ position: 'absolute' }} className="grid min-w-56 p-1">
      <StateMenu
        states={long}
        lockedNote="Locked while Release notes and changelog agent works. Stop the agent to move it yourself."
        onSelect={() => undefined}
        onClose={() => undefined}
      />
    </div>,
  );
  const list = page.getByTestId(ids.stateMenu);
  const rows = page.getByTestId(ids.stateMenuOption);

  // The long note wraps and does not set the width: the longest row does.
  expect((await list.boundingBox())!.width).toBeLessThan(340);
  expect(await list.evaluate((el) => el.scrollWidth - el.clientWidth)).toBe(0);
  const panel = (await page.getByTestId('panel').boundingBox())!;
  const box = (await list.boundingBox())!;
  expect(box.x + box.width).toBeLessThanOrEqual(panel.x + panel.width);
  // One line each: the name and the category are no taller than a line of their text.
  const tallest = await rows.evaluateAll((els) =>
    Math.max(...els.flatMap((el) => [...el.children].map((c) => c.getBoundingClientRect().height))),
  );
  expect(tallest).toBeLessThan(24);
});
