import { expect, test } from '@playwright/experimental-ct-react';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { workItemTestIds } from '../../workItem/testIds';
import { checkoutMeasure, measuredResult, stubMeasurePage } from '../ct/stubMeasurePage';
import { featureTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

test('MeasureSection_WhenSet_ShouldShowEveryPartAndNoResult', async ({ mount, page }) => {
  await stubMeasurePage(page, checkoutMeasure);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.measureWhatView)).toHaveText(checkoutMeasure.what);
  for (const part of [
    checkoutMeasure.today,
    checkoutMeasure.target,
    checkoutMeasure.by,
    checkoutMeasure.source,
  ]) {
    await expect(screen.getByTestId(ids.measureCells)).toContainText(part);
  }
  await expect(screen.getByTestId(ids.measureResult)).toHaveCount(0);
});

for (const [met, chip] of [
  [true, 'Met'],
  [false, 'Not met'],
] as const) {
  test(`MeasureSection_WhenResultIs${chip}_ShouldShowChipValueAndDay`, async ({ mount, page }) => {
    await stubMeasurePage(page, { ...checkoutMeasure, result: { ...measuredResult, met } });
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

    await expect(screen.getByTestId(ids.measureChip)).toHaveText(chip);
    await expect(screen.getByTestId(ids.measureResult)).toContainText('24%');
    await expect(screen.getByTestId(ids.measureResult)).toContainText('measured 31 Jan');
  });
}

test('MeasureSection_WhenMetNotKnown_ShouldShowNoChip', async ({ mount, page }) => {
  await stubMeasurePage(page, { ...checkoutMeasure, result: { ...measuredResult, met: null } });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.measureResult)).toContainText('24%');
  await expect(screen.getByTestId(ids.measureChip)).toHaveCount(0);
});

test('MeasureSection_WhenEmpty_ShouldSayPlanningNeedsOne', async ({ mount, page }) => {
  await stubMeasurePage(page, null);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.measureEmpty)).toHaveText(
    'No measure yet. Planning this Feature needs one.',
  );
});

test('MeasureSection_WhenFilledAndSaved_ShouldSendTheWholeMeasure', async ({ mount, page }) => {
  const api = await stubMeasurePage(page, null);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.measureEdit).click();
  await screen.getByTestId(ids.measureWhat).fill('Talks with a question');
  await screen.getByTestId(ids.measureToday).fill('0%');
  await screen.getByTestId(ids.measureTarget).fill('20%');
  await screen.getByTestId(ids.measureBy).fill('March');
  await screen.getByTestId(ids.measureSource).fill('Findings');
  await expect(
    screen.getByTestId(ids.measure).getByRole('img', { name: 'Unsaved change' }),
  ).toBeVisible();
  await screen.getByTestId(workItemTestIds.save).click();

  await expect
    .poll(() => api.patches[0]?.changes.measure)
    .toEqual({
      value: {
        what: 'Talks with a question',
        today: '0%',
        target: '20%',
        by: 'March',
        source: 'Findings',
        result: null,
      },
    });
});

test('MeasureSection_WhenEveryPartCleared_ShouldSaveNull', async ({ mount, page }) => {
  const api = await stubMeasurePage(page, checkoutMeasure);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.measureEdit).click();
  for (const id of [
    ids.measureWhat,
    ids.measureToday,
    ids.measureTarget,
    ids.measureBy,
    ids.measureSource,
  ]) {
    await screen.getByTestId(id).fill('');
  }
  await screen.getByTestId(workItemTestIds.save).click();

  await expect.poll(() => api.patches[0]?.changes.measure).toEqual({ value: null });
});

test('MeasureSection_WhenResultValueChanges_ShouldAskForItsOwnDay', async ({ mount, page }) => {
  const api = await stubMeasurePage(page, { ...checkoutMeasure, result: measuredResult });
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  await screen.getByTestId(ids.measureEdit).click();

  await screen.getByTestId(ids.measureValue).fill('31%');

  await expect(screen.getByTestId(ids.measureOn)).toHaveValue('');
  await expect(screen.getByTestId(ids.measureMet)).toHaveValue('');
  await screen.getByTestId(ids.measureValue).fill('24%');
  await expect(screen.getByTestId(ids.measureOn)).toHaveValue('2027-01-31');
  await expect(screen.getByTestId(ids.measureMet)).toHaveValue('met');
  await expect(screen.getByTestId(workItemTestIds.save)).toBeDisabled();

  await screen.getByTestId(ids.measureValue).fill('31%');
  await screen.getByTestId(workItemTestIds.save).click();
  await expect
    .poll(() => api.patches[0]?.changes.measure?.value?.result)
    .toEqual({ value: '31%', met: null });
});

for (const [part, field, text, stored] of [
  ['Target', ids.measureTarget, '60%', checkoutMeasure.target],
  ['What', ids.measureWhat, 'Orders placed from the phone', checkoutMeasure.what],
] as const) {
  test(`MeasureSection_When${part}Changes_ShouldDropTheAnswerAndKeepTheResult`, async ({
    mount,
    page,
  }) => {
    const api = await stubMeasurePage(page, { ...checkoutMeasure, result: measuredResult });
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
    await screen.getByTestId(ids.measureEdit).click();

    await screen.getByTestId(field).fill(text);

    await expect(screen.getByTestId(ids.measureMet)).toHaveValue('');
    await expect(screen.getByTestId(ids.measureValue)).toHaveValue(measuredResult.value);
    await expect(screen.getByTestId(ids.measureOn)).toHaveValue(measuredResult.on);
    await screen.getByTestId(field).fill(stored);
    await expect(screen.getByTestId(ids.measureMet)).toHaveValue('met');
    await expect(screen.getByTestId(workItemTestIds.save)).toBeDisabled();

    await screen.getByTestId(field).fill(text);
    await screen.getByTestId(ids.measureMet).selectOption('notMet');
    await screen.getByTestId(field).fill(`${text}!`);
    await screen.getByTestId(workItemTestIds.save).click();
    await expect
      .poll(() => api.patches[0]?.changes.measure?.value?.result)
      .toEqual({ value: measuredResult.value, on: measuredResult.on, met: false });
  });
}

test('MeasureSection_WhenAPartIsRefused_ShouldShowTheMessageAtThatPart', async ({
  mount,
  page,
}) => {
  const message =
    'The measure\'s target can\'t be "tbc". Decide it now; the owner can change it later.';
  await stubMeasurePage(page, checkoutMeasure, () => ({
    status: 400,
    body: { error: message, code: 'validation', field: 'measure.target' },
  }));
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await screen.getByTestId(ids.measureEdit).click();
  await screen.getByTestId(ids.measureTarget).fill('tbc');
  await screen.getByTestId(workItemTestIds.save).click();

  await expect(screen.getByTestId(ids.measureError)).toHaveText(message);
  await expect(screen.getByTestId(ids.measureTarget)).toHaveAttribute('aria-invalid', 'true');
  await expect(screen.getByTestId(ids.measureTarget)).toHaveAccessibleName('Target');
  await expect(screen.getByTestId(ids.measureTarget)).toHaveAccessibleDescription(message);
  await expect(screen.getByTestId(ids.measureToday)).toHaveAttribute('aria-invalid', 'false');
});

test('MeasureSection_WhenWhatHasALineBreak_ShouldStayOneLine', async ({ mount, page }) => {
  await stubMeasurePage(page, checkoutMeasure);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);
  await screen.getByTestId(ids.measureEdit).click();

  await screen.getByTestId(ids.measureWhat).fill('Talks with\na question');
  await screen.getByTestId(ids.measureWhat).press('Enter');

  await expect(screen.getByTestId(ids.measureWhat)).toHaveValue('Talks with a question');
});
