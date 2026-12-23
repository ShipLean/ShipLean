import { expect, test } from '@playwright/experimental-ct-react';
import { crossProjectActionDetail, stubRetros } from '../../retros/ct/retroFixtures';
import { WorkItemRetroHarness } from '../../retros/workItem/ct/WorkItemRetroHarness';
import { story } from '../ct/fixtures';
import { stubApi } from '../ct/stubApi';
import { workItemTestIds as ids } from '../testIds';

const action = {
  ...story,
  type: { id: 'action' as const, name: 'Action item' },
  parent: null,
  acceptanceCriteria: [],
};

test('SectionChips_WhenPointsAreHidden_ShouldCountThemOnTheWhyChip', async ({ mount, page }) => {
  await stubApi(page, action);
  await stubRetros(page);
  await page.route(/\/api\/retros\/actions\/[^/]+$/, (r) =>
    r.fulfill({ json: crossProjectActionDetail }),
  );
  await mount(<WorkItemRetroHarness itemKey="SHIP-141" />, {
    hooksConfig: { route: '/p/SHIP/items/SHIP-141' },
  });
  const { points, hiddenPoints } = crossProjectActionDetail;
  await expect(page.getByTestId(ids.sectionChip).filter({ hasText: /^Why/ })).toHaveText(
    `Why${points.length + hiddenPoints}`,
  );
});
