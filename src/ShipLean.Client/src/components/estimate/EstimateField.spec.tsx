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

  await expect(page.getByTestId(ids.fieldInput)).toBeFocused();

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
  await expect(page.getByTestId(ids.sum)).toHaveCSS('font-weight', '600');
  await expect(page.getByTestId(ids.missing)).toHaveCSS('font-weight', '600');

  await page.getByTestId(ids.useSum).click();

  await expect(page.getByTestId(ids.fieldInput)).toBeFocused();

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
  await expect(page.getByTestId(ids.fieldNote)).toHaveText('Sum of 3 stories, plus 1 unestimated');
  await expect(page.getByTestId(ids.missing)).toHaveCSS('font-weight', '600');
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

for (const [childNoun, one] of [
  ['tasks', 'task'],
  ['stories', 'story'],
  ['items', 'item'],
] as const) {
  test(`A_sum_of_one_${one}_is_in_the_singular`, async ({ mount, page }) => {
    await mount(
      <EstimateFieldHarness
        tokens={{ ...SUM, unestimated: 0 }}
        childNoun={childNoun}
        childCount={1}
      />,
    );

    await expect(page.getByTestId(ids.fieldNote)).toHaveText(`Sum of 1 ${one}`);
  });
}

test('Discarding_replaces_text_typed_over_a_saved_estimate_that_was_never_a_number', async ({
  mount,
  page,
}) => {
  await mount(<EstimateFieldHarness tokens={TOKEN_SAMPLES.own} />);
  await page.getByTestId(ids.fieldInput).fill('lots');
  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('lots');

  await page.getByTestId(fieldHarnessIds.discard).click();

  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('600k');
});

test('A_stored_number_that_would_round_shows_every_digit_and_leaving_keeps_it', async ({
  mount,
  page,
}) => {
  await mount(<EstimateFieldHarness tokens={{ ...TOKEN_SAMPLES.own, own: 123_456 }} />);

  await expect(page.getByTestId(ids.fieldInput)).toHaveValue('123456');
  await page.getByTestId(ids.fieldInput).focus();
  await page.getByTestId(ids.fieldInput).blur();
  await expect(page.getByTestId(fieldHarnessIds.sent)).toHaveText('nothing');
});

test('The_placeholder_is_muted_and_the_note_is_announced', async ({ mount, page }) => {
  await mount(<EstimateFieldHarness tokens={TOKEN_SAMPLES.sumOnly} />);

  const colours = await page.getByTestId(ids.fieldInput).evaluate((input) => ({
    placeholder: getComputedStyle(input, '::placeholder').color,
    note: getComputedStyle(document.getElementById(input.getAttribute('aria-describedby')!)!).color,
  }));
  expect(colours.placeholder).toBe(colours.note);
  await expect(page.getByTestId(ids.fieldNote)).toHaveAttribute('aria-live', 'polite');
});
