import { expect, test } from '@playwright/experimental-ct-react';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { attachment, stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { mockups, stubMockups } from '../mockups/ct/stubMockups';
import { stubDesignOn } from '../ct/stubDesign';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0] &
  Parameters<typeof stubDesignOn>[0];

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

const picture = (id: string, name: string, marked: boolean): AttachmentDto => ({
  ...attachment(id, name, priya, 90112),
  contentType: 'image/png',
  kind: 'image',
  screenMockup: marked,
});

const markdown: AttachmentDto = {
  ...attachment('m1', 'notes.md', priya, 1024),
  contentType: 'text/markdown',
  kind: 'markdown',
};

const json = (body: unknown, status = 200) => ({
  status,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

// Stubs the rail's attachments with a list the screen-mockup POST updates, as the server does. `refuse` answers the POST with a 400.
async function stubAll(
  page: StubbedPage,
  initial: AttachmentDto[],
  options: { designOn?: boolean; refuse?: string } = {},
) {
  let list = initial;
  const posted: { id: string; screenMockup: boolean }[] = [];
  await stubApi(page, feature);
  await stubSide(page, priya, initial, []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  await stubDesignOn(page, options.designOn ?? true);
  // The Mock-ups strip reads the Feature's mock-ups on its own; answer it so the harness has no stray alert.
  await stubMockups(page, mockups(0, 0));
  await page.route('**/api/work-items/*/attachments', (r) => r.fulfill(json(list)));
  await page.route('**/api/attachments/*/screen-mockup', (r) => {
    if (options.refuse) return r.fulfill(json({ error: options.refuse, code: 'validation' }, 400));
    const id = new URL(r.request().url()).pathname.split('/').slice(-2)[0] as string;
    const { screenMockup } = r.request().postDataJSON() as { screenMockup: boolean };
    posted.push({ id, screenMockup });
    list = list.map((a) => (a.id === id ? { ...a, screenMockup } : a));
    return r.fulfill(json(list.find((a) => a.id === id)));
  });
  return { posted };
}

test('Rail_WhenDesignOn_ShouldShowAPressedToggleOnEachMarkedFile', async ({ mount, page }) => {
  await stubAll(page, [picture('i1', 'a.png', true), picture('i2', 'b.png', false), markdown]);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  const marked = screen.getByTestId(ids.railGroupMockup).getByTestId(ids.railItemMockupToggle);
  await expect(marked).toHaveCount(1);
  await expect(marked).toHaveAttribute('aria-pressed', 'true');
  await expect(marked).toHaveAccessibleName('Screen mock-up: a.png');
  const other = screen.getByTestId(ids.railGroupImage).getByTestId(ids.railItemMockupToggle);
  await expect(other).toHaveAttribute('aria-pressed', 'false');
  await expect(screen.getByTestId(ids.railMockupHint)).toContainText('▣ marks a picture or page');
});

test('Rail_WhenToggleOnAnImage_ShouldPostTrueAndMoveItToScreenMockups', async ({ mount, page }) => {
  const { posted } = await stubAll(page, [picture('i2', 'b.png', false)]);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.railItemMockupToggle).click();

  await expect(
    screen.getByTestId(ids.railGroupMockup).getByTestId(ids.railItemMockupToggle),
  ).toHaveAttribute('aria-pressed', 'true');
  await expect(screen.getByTestId(ids.railGroupImage)).toHaveCount(0);
  expect(posted).toEqual([{ id: 'i2', screenMockup: true }]);
});

test('Rail_WhenToggleOnAMarkedFile_ShouldPostFalse', async ({ mount, page }) => {
  const { posted } = await stubAll(page, [picture('i1', 'a.png', true)]);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.railItemMockupToggle).click();

  await expect(screen.getByTestId(ids.railGroupImage)).toBeVisible();
  await expect(screen.getByTestId(ids.railGroupMockup)).toHaveCount(0);
  expect(posted).toEqual([{ id: 'i1', screenMockup: false }]);
});

test('Rail_WhenMarkdownFile_ShouldHaveNoToggle', async ({ mount, page }) => {
  await stubAll(page, [markdown]);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.railGroupMarkdown)).toContainText('notes.md');
  await expect(screen.getByTestId(ids.railItemMockupToggle)).toHaveCount(0);
});

test('Rail_WhenDesignOff_ShouldHaveNoToggleAndNoHint', async ({ mount, page }) => {
  await stubAll(page, [picture('i1', 'a.png', true)], { designOn: false });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.railGroupImage)).toContainText('a.png');
  await expect(screen.getByTestId(ids.railItemMockupToggle)).toHaveCount(0);
  await expect(screen.getByTestId(ids.railMockupHint)).toHaveCount(0);
});

test('Rail_WhenMoreThanFourMarked_ShouldShowNMoreAndExpand', async ({ mount, page }) => {
  await stubAll(
    page,
    [1, 2, 3, 4, 5, 6].map((n) => picture(`i${n}`, `s${n}.png`, true)),
  );
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  const group = screen.getByTestId(ids.railGroupMockup);
  await expect(group.getByTestId(ids.railItem)).toHaveCount(4);
  await expect(group.getByTestId(ids.railMockupMore)).toHaveText('2 more');
  await group.getByTestId(ids.railMockupMore).click();
  await expect(group.getByTestId(ids.railItem)).toHaveCount(6);
  await expect(group.getByTestId(ids.railMockupMore)).toHaveCount(0);
});

test('Rail_WhenServerRefuses_ShouldShowItsMessage', async ({ mount, page }) => {
  await stubAll(page, [picture('i2', 'b.png', false)], {
    refuse: "Only a Feature's files can be screen mock-ups.",
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.railItemMockupToggle).click();

  await expect(screen.getByTestId(ids.railError)).toContainText(
    "Only a Feature's files can be screen mock-ups.",
  );
});
