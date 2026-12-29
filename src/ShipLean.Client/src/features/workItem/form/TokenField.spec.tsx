import { expect, test } from '@playwright/experimental-ct-react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { stubProjectApi } from '../../../pages/pagesFixtures';
import { ItemPeekHarness } from '../../itemPeek/ct/ItemPeekHarness';
import { itemPeekTestIds } from '../../itemPeek/testIds';
import { withTokens } from '../../../components/estimate/ct/tokenSamples';
import { estimateTestIds } from '../../../components/estimate/testIds';
import { bug, mei, story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { SideRailHarness } from '../ct/SideRailHarness';
import { stubSide } from '../ct/stubSide';
import { workItemHarnessIds as harness } from '../ct/harnessIds';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };

const task = (number: number) => ({
  ...story,
  id: `t${number}`,
  key: `SHIP-${number}`,
  type: { id: 'task' as const, name: 'Task' },
});

const summed: TokenEstimateDto = {
  own: null,
  childSum: 220_000,
  left: 150_000,
  unestimated: 1,
  sumOver: false,
};

const tokenStory = (tokens: TokenEstimateDto): WorkItemDto =>
  withTokens(
    { ...story, childPoints: null, sumWarn: false, children: [1, 2, 3, 4].map(task) },
    tokens,
  ) as unknown as WorkItemDto;

const own = (value: number | null): WorkItemDto => tokenStory({ ...summed, own: value });

test('sumShows_thenTypingReplacesIt', async ({ mount, page }) => {
  const api = await stubApi(page, tokenStory(summed));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const input = screen.getByTestId(estimateTestIds.fieldInput);

  await expect(screen.getByTestId(ids.points)).toHaveCount(0);
  await expect(input).toHaveValue('');
  await expect(input).toHaveAttribute('placeholder', 'Σ220k');
  await expect(screen.getByTestId(estimateTestIds.fieldNote)).toHaveText(
    'Sum of 4 tasks, plus 1 unestimated',
  );

  await input.fill('60k');

  await expect(screen.getByTestId(estimateTestIds.sum)).toHaveText('Σ220k');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Unsaved: Estimate');
  await expect(screen.getByTestId(ids.changedDot)).toHaveCount(1);

  // The item is read again after the save: the sum under the field is the new one.
  // The stub raises the revision when it takes the save.
  api.setCurrent(tokenStory({ ...summed, own: 60_000, childSum: 250_000 }));
  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  await expect(screen.getByTestId(estimateTestIds.sum)).toHaveText('Σ250k');
  expect(api.patches[0].changes.estimateTokens).toEqual({ value: 60_000 });
  expect(api.patches[0].changes.points).toBeNull();
});

test('estimateUntouched_isNotSent', async ({ mount, page }) => {
  const api = await stubApi(page, own(60_000));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  await screen.getByTestId(ids.title).fill('Another title');
  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  expect(api.patches[0].changes.estimateTokens).toBeNull();
});

test('useTheSum_savesNull', async ({ mount, page }) => {
  const api = await stubApi(page, own(600_000));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await expect(screen.getByTestId(estimateTestIds.fieldInput)).toHaveValue('600k');

  await screen.getByTestId(estimateTestIds.useSum).click();
  api.setCurrent(own(null));
  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 8');
  expect(api.patches[0].changes.estimateTokens).toEqual({ value: null });
});

test('sixty_offersSixtyK', async ({ mount, page }) => {
  const api = await stubApi(page, own(null));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  await screen.getByTestId(estimateTestIds.fieldInput).fill('60');
  await screen.getByTestId(estimateTestIds.useThousands).click();
  await screen.getByTestId(ids.save).click();

  await expect.poll(() => api.patches.length).toBe(1);
  expect(api.patches[0].changes.estimateTokens).toEqual({ value: 60_000 });
});

test('words_blockSave', async ({ mount, page }) => {
  const api = await stubApi(page, own(600_000));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const input = screen.getByTestId(estimateTestIds.fieldInput);

  await input.fill('lots');

  await expect(input).toHaveValue('lots');
  await expect(input).toHaveAttribute('aria-invalid', 'true');
  await expect(screen.getByTestId(ids.save)).toBeDisabled();
  await page.keyboard.press('Control+s');
  expect(api.patches).toHaveLength(0);

  await screen.getByTestId(ids.discard).click();

  await expect(input).toHaveValue('600k');
  await expect(input).toHaveAttribute('aria-invalid', 'false');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 7');
  expect(api.patches).toHaveLength(0);
});

test('conflict_showsTheirs', async ({ mount, page }) => {
  const theirs = { ...own(90_000), revision: 8, changedBy: mei };
  const api = await stubApi(page, own(600_000), () => {
    // Their save came first, so the server also answers a read with it from now on.
    api.setCurrent(theirs);
    return {
      status: 409,
      body: {
        error: 'Stale revision.',
        code: 'conflict',
        current: theirs,
        theirChanges: [
          {
            rev: 8,
            changedBy: mei,
            agentName: null,
            changedAt: '2026-10-21T09:00:00+00:00',
            changedAtLabel: '21 Oct',
            changes: [
              {
                field: 'estimateTokens',
                from: 600_000,
                to: 90_000,
                fromLabel: null,
                toLabel: null,
              },
            ],
          },
        ],
      },
    };
  });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);

  await screen.getByTestId(estimateTestIds.fieldInput).fill('70k');
  await screen.getByTestId(ids.save).click();

  await expect(screen.getByTestId(ids.conflictTheirChange)).toContainText('Estimate by');
  await expect(screen.getByTestId(ids.conflictAlsoMine)).toBeVisible();
  await expect(screen.getByTestId(ids.conflictMine)).toHaveText('Estimate');

  await screen.getByTestId(ids.conflictReloadTheirs).click();

  await expect(screen.getByTestId(estimateTestIds.fieldInput)).toHaveValue('90k');
});

test('history_namesAndWritesTheEstimate', async ({ mount, page }) => {
  await stubApi(page, own(90_000));
  await stubSide(
    page,
    mei,
    [],
    [
      {
        rev: 8,
        changedBy: mei,
        agentName: null,
        origin: 'user',
        webhook: null,
        changedAt: '2026-10-21T09:00:00+00:00',
        changedAtLabel: '21 Oct',
        changes: [
          { field: 'estimateTokens', from: null, to: 90_000, fromLabel: null, toLabel: null },
        ],
      },
    ],
  );
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);
  await expect(screen.getByTestId(ids.revisionChange)).toHaveText(/Estimate\s*none → 90k/);
  await expect(screen.getByTestId(ids.historyHint)).not.toContainText('Story points');
});

// A project's unit switching adds no revision to an item that already has its estimate or points.
const pointed: WorkItemDto = { ...story, points: 5 };

test('history_writesAClearedFieldFromItsLabel', async ({ mount, page }) => {
  await stubApi(page, own(90_000));
  await stubSide(
    page,
    mei,
    [],
    [
      {
        rev: 8,
        changedBy: mei,
        agentName: null,
        origin: 'user',
        webhook: null,
        changedAt: '2026-10-21T09:00:00+00:00',
        changedAtLabel: '21 Oct',
        changes: [
          { field: 'assignee', from: mei.id, to: null, fromLabel: mei.name, toLabel: null },
        ],
      },
    ],
  );
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);
  await expect(screen.getByTestId(ids.revisionChange)).toContainText(`${mei.name} → none`);
});

test('unitSwitchedToTokens_sameRevision_showsTheEstimate', async ({ mount, page }) => {
  const api = await stubApi(page, pointed);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await expect(screen.getByTestId(ids.points)).toHaveValue('5');

  api.setCurrent(own(60_000));
  await screen.getByTestId(harness.refetch).click();

  await expect(screen.getByTestId(estimateTestIds.fieldInput)).toHaveValue('60k');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 7');
});

test('unitSwitchedToPoints_sameRevision_showsThePoints', async ({ mount, page }) => {
  const api = await stubApi(page, own(600_000));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await expect(screen.getByTestId(estimateTestIds.fieldInput)).toHaveValue('600k');

  api.setCurrent(pointed);
  await screen.getByTestId(harness.refetch).click();

  await expect(screen.getByTestId(ids.points)).toHaveValue('5');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Saved · revision 7');
});

test('dirtyForm_sameRevisionRefetch_keepsWhatWasTyped', async ({ mount, page }) => {
  const api = await stubApi(page, own(600_000));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const input = screen.getByTestId(estimateTestIds.fieldInput);
  await input.fill('70k');

  api.setCurrent(tokenStory({ ...summed, own: 90_000, childSum: 250_000 }));
  await screen.getByTestId(harness.refetch).click();

  await expect(screen.getByTestId(estimateTestIds.sum)).toHaveText('Σ250k');
  await expect(input).toHaveValue('70k');
  await expect(screen.getByTestId(ids.saveState)).toHaveText('Unsaved: Estimate');
});

test('refetchAtSameRevision_showsTheNewSumAndChildren', async ({ mount, page }) => {
  const api = await stubApi(page, tokenStory(summed));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  const input = screen.getByTestId(estimateTestIds.fieldInput);
  await expect(input).toHaveAttribute('placeholder', 'Σ220k');

  api.setCurrent({
    ...tokenStory({ ...summed, childSum: 250_000 }),
    children: [1, 2, 3, 4, 5].map(task),
  } as unknown as WorkItemDto);
  await screen.getByTestId(harness.refetch).click();

  await expect(input).toHaveAttribute('placeholder', 'Σ250k');
  await expect(screen.getByTestId(estimateTestIds.fieldNote)).toHaveText(
    'Sum of 5 tasks, plus 1 unestimated',
  );
});

test('saveAnyway_whenTheTextIsNotANumber_isOff', async ({ mount, page }) => {
  const api = await stubApi(page, own(600_000));
  // The rendering never answers, so Save asks before the description goes in.
  await page.route('**/api/markdown/render', () => new Promise<void>(() => {}));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, route);
  await screen.getByTestId(ids.descriptionEdit).click();
  await screen.getByTestId(ids.descriptionInput).fill('Plain words');
  await screen.getByTestId(ids.save).click();
  await expect(screen.getByTestId(ids.saveConfirmOk)).toBeEnabled();

  await screen.getByTestId(estimateTestIds.fieldInput).fill('lots');

  await expect(screen.getByTestId(ids.saveConfirmOk)).toBeDisabled();
  expect(api.patches).toHaveLength(0);
});

test('saveInTheModal_readsThePageUnderItAgain_andOnlyItsItem', async ({ mount, page }) => {
  await stubProjectApi(page);
  const json = (body: unknown) => ({
    status: 200,
    contentType: 'application/json',
    body: JSON.stringify(body),
  });
  const under = { ...bug, projectId: 'id-SHIP', tokens: summed };
  const inModal = { ...own(600_000), projectId: 'id-SHIP' };
  for (const item of [under, inModal]) {
    await page.route(`**/api/projects/id-SHIP/work-items/by-key/${item.key}`, (r) =>
      r.fulfill(json(item)),
    );
  }
  await page.route('**/api/work-items/*/comments', (r) => r.fulfill(json([])));
  await page.route(`**/api/work-items/${inModal.id}`, (r) =>
    r.fulfill(json({ id: inModal.id, key: inModal.key, revision: 8, changes: [], notices: [] })),
  );
  const requests: string[] = [];
  page.on('request', (request) => requests.push(request.url()));
  const underReads = () => requests.filter((url) => url.endsWith(`/by-key/${under.key}`)).length;
  const underExtras = () => requests.filter((url) => url.includes(`/work-items/${under.id}/`));
  await mount(<ItemPeekHarness itemKey="SHIP-141" />, {
    hooksConfig: { fullWindow: true, route: `/p/SHIP/items/${under.key}` },
  });
  await expect.poll(() => underExtras().length).toBeGreaterThan(0);
  await page.getByTestId(itemPeekTestIds.link).click();
  const dialog = page.getByTestId(itemPeekTestIds.dialog);
  await dialog.getByTestId(estimateTestIds.fieldInput).fill('60k');
  await page.waitForLoadState('networkidle');
  const reads = underReads();
  const extras = underExtras().length;

  await dialog.getByTestId(ids.save).click();

  await expect.poll(underReads).toBe(reads + 1);
  await page.waitForLoadState('networkidle');
  expect(underExtras()).toHaveLength(extras);
});
