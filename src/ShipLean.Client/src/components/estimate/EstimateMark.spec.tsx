import { expect, test } from '@playwright/experimental-ct-react';
import { TOKEN_SAMPLES } from './ct/tokenSamples';
import { EstimateMark } from './EstimateMark';
import { EstimateTotal } from './EstimateTotal';
import { estimateTestIds as ids } from './testIds';

const AMBER = { light: 'rgb(183, 112, 27)', dark: 'rgb(244, 207, 114)' };

for (const theme of ['light', 'dark'] as const) {
  const hooks = { hooksConfig: { theme } };

  test(`Own_estimate_is_bold_in_${theme}`, async ({ mount, page }) => {
    await mount(<EstimateMark tokens={TOKEN_SAMPLES.own} type="story" />, hooks);

    await expect(page.getByTestId(ids.own)).toHaveText('600k');
    await expect(page.getByTestId(ids.own)).toHaveCSS('font-weight', '600');
    await expect(page.getByTestId(ids.own)).not.toHaveCSS('color', AMBER[theme]);
    await expect(page.getByTestId(ids.sum)).toHaveCount(0);
    await expect(page.getByTestId(ids.mark)).toHaveAttribute(
      'title',
      'Own estimate: 600,000 tokens',
    );
  });

  test(`Own_estimate_on_a_task_over_100k_is_amber_in_${theme}`, async ({ mount, page }) => {
    await mount(<EstimateMark tokens={TOKEN_SAMPLES.largeTask} type="task" />, hooks);

    await expect(page.getByTestId(ids.own)).toHaveText('120k');
    await expect(page.getByTestId(ids.own)).toHaveCSS('color', AMBER[theme]);
    await expect(page.getByTestId(ids.mark)).toHaveAttribute(
      'title',
      'Own estimate: 120,000 tokens. Over 100k: consider splitting it',
    );
  });

  test(`Own_estimate_and_a_sum_show_both_in_${theme}`, async ({ mount, page }) => {
    await mount(<EstimateMark tokens={TOKEN_SAMPLES.ownAndSum} type="story" />, hooks);

    await expect(page.getByTestId(ids.own)).toHaveText('600k');
    await expect(page.getByTestId(ids.sum)).toHaveText('Σ750k');
    await expect(page.getByTestId(ids.sum)).not.toHaveCSS('color', AMBER[theme]);
    await expect(page.getByTestId(ids.mark)).toHaveAttribute(
      'title',
      'Own estimate: 600,000 tokens. Its children add up to 750,000',
    );
  });

  test(`Sum_well_over_the_own_estimate_is_amber_in_${theme}`, async ({ mount, page }) => {
    await mount(
      <EstimateMark
        tokens={{ ...TOKEN_SAMPLES.ownAndSum, childSum: 900_000, sumOver: true }}
        type="story"
      />,
      hooks,
    );

    await expect(page.getByTestId(ids.sum)).toHaveCSS('color', AMBER[theme]);
    await expect(page.getByTestId(ids.sum)).toHaveCSS('font-weight', '600');
  });

  test(`Own_estimate_and_a_sum_with_some_unestimated_shows_only_both_in_${theme}`, async ({
    mount,
    page,
  }) => {
    await mount(
      <EstimateMark tokens={{ ...TOKEN_SAMPLES.ownAndSum, unestimated: 2 }} type="story" />,
      hooks,
    );

    await expect(page.getByTestId(ids.mark)).toHaveText('600kΣ750k');
    await expect(page.getByTestId(ids.missing)).toHaveCount(0);
  });

  test(`Sum_only_is_marked_and_counts_the_unestimated_in_${theme}`, async ({ mount, page }) => {
    await mount(<EstimateMark tokens={TOKEN_SAMPLES.sumOnly} type="story" />, hooks);

    await expect(page.getByTestId(ids.sum)).toHaveText('Σ590k');
    await expect(page.getByTestId(ids.missing)).toHaveText('+1?');
    await expect(page.getByTestId(ids.missing)).toHaveCSS('color', AMBER[theme]);
    await expect(page.getByTestId(ids.own)).toHaveCount(0);
    await expect(page.getByTestId(ids.mark)).toHaveAttribute(
      'title',
      'Sum of what is under it: 590,000 tokens, plus 1 unestimated',
    );
  });

  test(`Nothing_estimated_is_an_amber_question_mark_in_${theme}`, async ({ mount, page }) => {
    await mount(<EstimateMark tokens={TOKEN_SAMPLES.none} type="story" />, hooks);

    await expect(page.getByTestId(ids.none)).toHaveText('?');
    await expect(page.getByTestId(ids.none)).toHaveCSS('color', AMBER[theme]);
    await expect(page.getByTestId(ids.mark)).toHaveAttribute('title', 'Not estimated');
  });
}

const TOTAL = { total: 470_000, left: 180_000, unestimated: 2 };

test('Total_shows_the_total_and_how_many_are_missing', async ({ mount, page }) => {
  await mount(<EstimateTotal tokens={TOTAL} show="total" />);

  await expect(page.getByTestId(ids.total)).toHaveText('470k +2?');
  await expect(page.getByTestId(ids.totalMissing)).toHaveCSS('color', AMBER.light);
  await expect(page.getByTestId(ids.totalMissing)).toHaveCSS('font-weight', '600');
});

test('Total_shows_what_is_left_with_nothing_missing', async ({ mount, page }) => {
  await mount(<EstimateTotal tokens={{ ...TOTAL, unestimated: 0 }} show="left" />);

  await expect(page.getByTestId(ids.total)).toHaveText('180k');
  await expect(page.getByTestId(ids.totalMissing)).toHaveCount(0);
});

for (const show of ['total', 'left'] as const) {
  test(`Total_of_nothing_estimated_is_a_question_mark_not_0_for_${show}`, async ({
    mount,
    page,
  }) => {
    await mount(<EstimateTotal tokens={{ total: 0, left: 0, unestimated: 3 }} show={show} />);

    await expect(page.getByTestId(ids.total)).toHaveText('?');
    await expect(page.getByTestId(ids.total)).toHaveCSS('color', AMBER.light);
    await expect(page.getByTestId(ids.total)).toHaveAttribute('title', 'Not estimated: 3 items');
  });
}

test('Total_of_an_empty_group_is_0', async ({ mount, page }) => {
  await mount(<EstimateTotal tokens={{ total: 0, left: 0, unestimated: 0 }} show="total" />);

  await expect(page.getByTestId(ids.total)).toHaveText('0');
});

for (const theme of ['light', 'dark'] as const) {
  test(`Amber_on_a_task_card_is_dark_enough_to_read_in_${theme}`, async ({ mount, page }) => {
    await mount(
      <div className="paper paper-postit">
        <EstimateMark tokens={TOKEN_SAMPLES.none} type="task" />
      </div>,
      { hooksConfig: { theme } },
    );

    await expect(page.getByTestId(ids.none)).toHaveCSS('color', 'rgb(154, 84, 16)');
  });
}
