import { expect, test } from '@playwright/experimental-ct-react';
import { EstimateFieldHarness } from './ct/EstimateFieldHarness';
import { fieldHarnessIds } from './ct/harnessIds';
import { TOKEN_SAMPLES } from './ct/tokenSamples';
import { estimateTestIds as ids } from './testIds';

const SUM = { own: null, childSum: 165_000, left: 165_000, unestimated: 0, sumOver: false };

test('Not_a_number_is_refused_in_red_and_gives_undefined', async ({ mount, page }) => {
  await mount(<EstimateFieldHarness tokens={SUM} />);

  await page.getByTestId(ids.fieldInput).fill('lots');

  await expect(page.getByTestId(ids.fieldNote)).toHaveText('Type a number, such as 60k or 1.5m');
  await expect(page.getByTestId(ids.fieldNote)).toHaveCSS('color', 'rgb(194, 53, 59)');
  await expect(page.getByTestId(ids.fieldInput)).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByTestId(fieldHarnessIds.sent)).toHaveText('undefined');
});

test('A_small_plain_number_offers_thousands', async ({ mount, page }) => {
  await mount(<EstimateFieldHarness tokens={SUM} />);

  await page.getByTestId(ids.fieldInput).fill('60');

  await expect(page.getByTestId(ids.fieldNote)).toHaveText('60 tokens. Use 60k');
  await expect(page.getByTestId(fieldHarnessIds.sent)).toHaveText('60');

  await page.getByTestId(ids.useThousands).click();

  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('60k');
  await expect(page.getByTestId(fieldHarnessIds.sent)).toHaveText('60000');
});

test('An_own_estimate_with_a_sum_offers_the_sum', async ({ mount, page }) => {
  await mount(
    <EstimateFieldHarness
      tokens={{ own: 120_000, childSum: 165_000, left: 120_000, unestimated: 1, sumOver: true }}
    />,
  );

  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('120k');
  await expect(page.getByTestId(ids.fieldNote)).toHaveText(
    'Own estimate. Children: Σ165k +1?Use the sum',
  );
  await expect(page.getByTestId(ids.sum)).toHaveCSS('color', 'rgb(183, 112, 27)');

  await page.getByTestId(ids.useSum).click();

  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('');
  await expect(page.getByTestId(fieldHarnessIds.sent)).toHaveText('null');
});

test('A_sum_within_a_quarter_of_the_typed_estimate_is_not_amber', async ({ mount, page }) => {
  await mount(<EstimateFieldHarness tokens={SUM} />);

  await page.getByTestId(ids.fieldInput).fill('150k');

  await expect(page.getByTestId(ids.sum)).toHaveText('Σ165k');
  await expect(page.getByTestId(ids.sum)).not.toHaveCSS('color', 'rgb(183, 112, 27)');
});

test('Only_a_sum_shows_it_as_the_placeholder', async ({ mount, page }) => {
  await mount(<EstimateFieldHarness tokens={TOKEN_SAMPLES.sumOnly} childNoun="stories" />);

  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('');
  await expect(page.getByTestId(ids.fieldInput)).toHaveAttribute('placeholder', 'Σ590k');
  await expect(page.getByTestId(ids.fieldNote)).toHaveText(
    'Sum of its stories, plus 1 unestimated',
  );
  await expect(page.getByTestId(ids.missing)).toHaveCSS('color', 'rgb(183, 112, 27)');
});

test('With_nothing_it_gives_an_example', async ({ mount, page }) => {
  await mount(<EstimateFieldHarness tokens={TOKEN_SAMPLES.none} />);

  await expect(page.getByTestId(ids.fieldInput)).toHaveAttribute('placeholder', '?');
  await expect(page.getByTestId(ids.fieldNote)).toHaveText('For example 60k or 1.5m');
  await expect(page.getByTestId(fieldHarnessIds.sent)).toHaveText('nothing');
});

test('Discarding_the_draft_replaces_text_that_is_not_a_number', async ({ mount, page }) => {
  await mount(<EstimateFieldHarness tokens={TOKEN_SAMPLES.own} />);
  await page.getByTestId(ids.fieldInput).fill('70k');
  await page.getByTestId(ids.fieldInput).fill('70kx');

  await page.getByTestId(fieldHarnessIds.discard).click();

  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('600k');
});
