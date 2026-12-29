import { expect, test } from '@playwright/experimental-ct-react';
import { EstimateInput } from './EstimateInput';
import { estimateTestIds as ids } from './testIds';

type Commit = [number | null, boolean];

const keys: { name: string; text: string; key: string; commit: Commit }[] = [
  { name: 'Enter_saves_and_walks_down', text: '60k', key: 'Enter', commit: [60_000, true] },
  { name: 'Tab_saves', text: '1.5m', key: 'Tab', commit: [1_500_000, false] },
  { name: 'An_emptied_field_saves_no_estimate', text: '', key: 'Enter', commit: [null, true] },
];

for (const { name, text, key, commit } of keys) {
  test(name, async ({ mount, page }) => {
    const commits: Commit[] = [];
    await mount(
      <EstimateInput
        start="12k"
        seeded={false}
        label="Estimate for SHIP-1"
        onCommit={(value, walk) => commits.push([value, walk])}
        onCancel={() => {}}
      />,
    );
    const input = page.getByTestId(ids.input);
    await expect(input).toBeFocused();

    await input.fill(text);
    await input.press(key);

    await expect.poll(() => commits).toEqual([commit]);
  });
}

test('Esc_cancels_and_sends_nothing', async ({ mount, page }) => {
  const commits: Commit[] = [];
  let cancels = 0;
  await mount(
    <EstimateInput
      start="12k"
      seeded={false}
      label="Estimate for SHIP-1"
      onCommit={(value, walk) => commits.push([value, walk])}
      onCancel={() => cancels++}
    />,
  );

  await page.getByTestId(ids.input).fill('60k');
  await page.getByTestId(ids.input).press('Escape');
  await page.getByTestId(ids.input).blur();

  await expect.poll(() => cancels).toBe(1);
  expect(commits).toEqual([]);
});

test('An_invalid_value_stays_and_sends_nothing', async ({ mount, page }) => {
  const commits: Commit[] = [];
  await mount(
    <EstimateInput
      start=""
      seeded={false}
      label="Estimate for SHIP-1"
      onCommit={(value, walk) => commits.push([value, walk])}
      onCancel={() => {}}
    />,
  );
  const input = page.getByTestId(ids.input);

  await input.fill('1,5k');
  await input.press('Enter');
  await input.press('Tab');

  await expect(input).toHaveValue('1,5k');
  await expect(input).toHaveAttribute('aria-invalid', 'true');
  expect(commits).toEqual([]);
});

test('A_seeded_field_keeps_the_caret_after_what_was_typed', async ({ mount, page }) => {
  await mount(
    <EstimateInput start="6" seeded label="Estimate" onCommit={() => {}} onCancel={() => {}} />,
  );

  await page.getByTestId(ids.input).press('0');

  await expect(page.getByTestId(ids.input)).toHaveValue('60');
});
