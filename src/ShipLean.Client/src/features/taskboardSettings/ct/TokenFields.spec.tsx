import { expect, test } from '@playwright/experimental-ct-react';
import { PROJECT_ID } from '../../boardSettings/ct/boardSettingsFixtures';
import { TaskboardSettingsDialog } from '../TaskboardSettingsDialog';
import { taskboardSettingsTestIds as ids } from '../testIds';
import { stubSettings, taskboardBoard } from './stubSettings';

const hooksConfig = { route: '/p/SHIP/sprints/s1/taskboard' };

test('TaskboardFields_WhenTokenProject_ShouldSayEstimate', async ({ mount, page }) => {
  await stubSettings(
    page,
    taskboardBoard({
      cardFields: [
        {
          type: 'task',
          showKey: true,
          showAssignee: true,
          showTags: true,
          showPoints: true,
          showEmptyFields: false,
          extraFields: [],
        },
      ],
    }),
  );
  await page.route('**/api/projects/by-key/SHIP', (route) =>
    route.fulfill({ json: { id: PROJECT_ID, key: 'SHIP', estimateUnit: 'tokens' } }),
  );
  await mount(
    <TaskboardSettingsDialog
      projectId={PROJECT_ID}
      section="fields"
      onSectionChange={() => undefined}
      onClose={() => undefined}
    />,
    { hooksConfig },
  );

  await expect(page.getByTestId(ids.fieldsCore)).toContainText('Estimate');
  await expect(page.getByTestId(ids.fieldsCore)).not.toContainText('Story points');
});
