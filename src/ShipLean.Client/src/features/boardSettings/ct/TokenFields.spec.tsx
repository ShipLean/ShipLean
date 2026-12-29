import { expect, test } from '@playwright/experimental-ct-react';
import { boardTestIds as cardIds } from '../../board/testIds';
import { criteriaTestIds } from '../../criteria/testIds';
import { BoardSettingsDialog } from '../BoardSettingsDialog';
import { boardSettingsTestIds as ids } from '../testIds';
import { boardSettingsDto, emptySettings, PROJECT_ID } from './boardSettingsFixtures';
import { stubBoard, styleRule } from './stubBoard';

const hooksConfig = { route: '/p/SHIP/boards/stories' };

const big = styleRule('big', 'Big', { field: 'estimateTokens', op: '>', value: 1 });

const settings = {
  ...emptySettings(),
  cardFields: [
    {
      type: 'story' as const,
      showKey: true,
      showAssignee: true,
      showTags: true,
      showPoints: true,
      showEmptyFields: false,
      extraFields: [],
    },
  ],
  styleRules: [big],
  swimlanes: [
    {
      id: 'l1',
      name: 'Large',
      colour: null,
      kind: 'criteria' as const,
      criteria: {
        match: 'all' as const,
        clauses: [{ field: 'estimateTokens', op: '>' as const, value: 100_000 }],
      },
    },
  ],
};

interface Routable {
  route(
    url: string,
    handler: (route: { fulfill(response: { json: unknown }): Promise<void> }) => Promise<void>,
  ): Promise<unknown>;
}

const tokenProject = (page: Routable) =>
  page.route('**/api/projects/by-key/SHIP', (route) =>
    route.fulfill({ json: { id: PROJECT_ID, key: 'SHIP', estimateUnit: 'tokens' } }),
  );

const dialog = (section: string) => (
  <BoardSettingsDialog
    projectId={PROJECT_ID}
    level="stories"
    section={section}
    onSectionChange={() => undefined}
    onClose={() => undefined}
  />
);

test('BoardFields_WhenTokenProject_ShouldSayEstimateAndPreviewTokens', async ({ mount, page }) => {
  await stubBoard(page, boardSettingsDto({ settings }));
  await tokenProject(page);
  await mount(dialog('fields'), { hooksConfig });

  await expect(page.getByTestId(ids.fieldsCore)).toContainText('Estimate');
  await expect(page.getByTestId(ids.fieldsCore)).not.toContainText('Story points');
  // The rule reads the estimate, so it styles the preview only when the sample card carries tokens.
  await expect(page.getByTestId(ids.fieldsPreview).getByTestId(cardIds.card)).toHaveAttribute(
    'data-rule',
    'big',
  );
});

test('BoardStyles_WhenTokenProject_ShouldPreviewSamplesWithTokens', async ({ mount, page }) => {
  await stubBoard(page, boardSettingsDto({ settings }));
  await tokenProject(page);
  await mount(dialog('styles'), { hooksConfig });

  const card = page.getByTestId(cardIds.card).filter({ hasText: 'KEY-129' });
  await expect(card).toHaveAttribute('data-rule', 'big');
});

test('BoardSwimlanes_WhenTokenProject_ShouldSayEstimate', async ({ mount, page }) => {
  await stubBoard(page, boardSettingsDto({ settings }));
  await tokenProject(page);
  await mount(dialog('swimlanes'), { hooksConfig });

  await expect(page.getByTestId(ids.laneNoDrops)).toContainText('severity, estimate, assignee');
  await expect(
    page.getByTestId(criteriaTestIds.field).locator('option[value="points"]'),
  ).toHaveCount(0);
});
