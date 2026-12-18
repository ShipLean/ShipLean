import { expect, test } from '@playwright/experimental-ct-react';
import { feature, stubFeature } from '../../feature/ct/stubFeature';
import { priya, story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { stubComments } from '../ct/stubDetails';
import { stubSide } from '../ct/stubSide';
import { WorkItemFormHarness } from '../ct/WorkItemFormHarness';
import { workItemTestIds as ids } from '../testIds';

test('FormHeader_WhenFeature_ShouldGoBackToFeaturesBacklog', async ({ mount, page }) => {
  await stubApi(page, feature);
  await stubSide(page, priya, [], []);
  await stubComments(page, priya, []);
  await stubFeature(page);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-100' },
  });

  const back = screen.getByTestId(ids.back);
  await expect(back).toHaveText('← Back to Features backlog');
  await expect(back).toHaveAttribute('href', '/p/SHIP/backlogs/features');
});

test('FormHeader_OnDesktop_ShouldShowMonoKeyWithCopyAndABorderlessLargeTitle', async ({
  mount,
  page,
}) => {
  await stubApi(page, story);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-141" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-141' },
  });

  await expect(screen.getByTestId(ids.copyKey)).toHaveAccessibleName('Copy SHIP-141');
  await expect(screen.getByTestId(ids.key)).toHaveCSS('font-weight', '400');
  const title = screen.getByTestId(ids.title);
  await expect(title).toHaveCSS('font-size', '18px');
  await expect(title).toHaveCSS('border-top-color', 'rgba(0, 0, 0, 0)');
});
