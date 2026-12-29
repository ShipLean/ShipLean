import { expect, test } from '@playwright/experimental-ct-react';
import type { Page } from 'playwright';
import type { AgentRunsDto } from '@shiplean/core/api/agentRuns';
import { activity, endedSession } from '../../../../agentPanel/ct/fixtures';
import { agentPanelTestIds as panel } from '../../../../agentPanel/testIds';
import { settingsTestIds as ids } from '../../../testIds';
import { InstanceAgentsSlot } from '../../../../../slots/InstanceAgentsSlot';
import { relayConnection } from '../../../../../pages/screenshots/fixtures/instanceAgentsStubs';
import { agentRunsPage } from './ct/runsFixtures';

const older: AgentRunsDto = {
  runs: [{ ...agentRunsPage.runs[1], id: 'r-old', startedLabel: 'Tue 01 Dec 10:00' }],
  total: 6,
  nextBefore: null,
};

const stub = async (page: Page, first: AgentRunsDto = agentRunsPage) => {
  const asked: string[] = [];
  await page.route('**/api/instance/agent-connections**', (route) =>
    route.fulfill({
      json: route.request().url().endsWith('/agent-connections')
        ? [relayConnection]
        : { lastDeliveredAt: null, lastDeliveredLabel: null, failedLast24h: 0, lastError: null },
    }),
  );
  await page.route('**/api/instance/agent-runs**', (route) => {
    const url = new URL(route.request().url());
    asked.push(url.pathname.replace('/api/instance/agent-runs', '') + url.search);
    if (url.pathname.endsWith('/agent-runs')) {
      if (url.searchParams.has('before')) return route.fulfill({ json: older });
      if (url.searchParams.get('words') === 'nothing')
        return route.fulfill({ json: { runs: [], total: 0, nextBefore: null } });
      return route.fulfill({ json: first });
    }
    return route.fulfill({
      json: endedSession('r-demo', {
        state: 'failed',
        activities: [activity('a1', 'error', 'ffmpeg is not installed')],
        endReason: 'agentError',
        endText: 'The agent reported an error: ffmpeg is not installed.',
      }),
    });
  });
  return asked;
};

const mountAt = (route = '/instance/agents') => ({ hooksConfig: { route } });
const slot = <InstanceAgentsSlot tab="agents" />;

test('AgentRuns_WhenOpened_ShouldListEveryKindOfRunWithItsStateAndReason', async ({
  mount,
  page,
}) => {
  await stub(page);
  const view = await mount(slot, mountAt());
  await expect(view.getByTestId(ids.agentRunsRow)).toHaveCount(5);
  await expect(view.getByTestId(ids.agentRunsCount)).toHaveText('5 runs');
  await expect(view.getByTestId(ids.agentRunsRowKind)).toHaveText([
    'Work item',
    'Demo',
    'Design',
    'Ritual',
    'Work item',
  ]);
  await expect(view.getByTestId(ids.agentRunsRowState)).toHaveText([
    'Working',
    'Failed',
    'Completed',
    'Stale',
    'Completed',
  ]);
  await expect(view.getByTestId(ids.agentRunsText).nth(1)).toContainText('ffmpeg');
});

test('AgentRuns_WhenARowIsClicked_ShouldOpenItsLogWithALinkToTheItemAndCloseAgain', async ({
  mount,
  page,
}) => {
  await stub(page);
  const view = await mount(slot, mountAt());
  await view.getByTestId(ids.agentRunsRow).nth(1).click();
  const detail = view.getByTestId(ids.agentRunsDetail);
  await expect(detail).toHaveAttribute('data-run-id', 'r-demo');
  await expect(detail.getByTestId(panel.activity)).toContainText('ffmpeg is not installed');
  await expect(detail.getByTestId(panel.sessionEnd)).toBeVisible();
  await expect(detail.getByTestId(ids.agentRunsSubjectLink)).toHaveAttribute(
    'href',
    '/p/SHIP/items/SHIP-180',
  );
  await view.getByTestId(ids.agentRunsOpen).nth(1).press('Enter');
  await expect(detail).toHaveCount(0);
});

test('AgentRuns_WhenARitualRunIsOpened_ShouldLinkToTheRitualWithThatRunOpen', async ({
  mount,
  page,
}) => {
  await stub(page);
  const view = await mount(slot, mountAt());
  await view.getByTestId(ids.agentRunsRow).nth(3).click();
  await expect(view.getByTestId(ids.agentRunsSubjectLink)).toHaveAttribute(
    'href',
    '/p/SHIP/rituals/rt-1?run=rr-1',
  );
});

test('AgentRuns_WhenTheAdminIsNotInTheProject_ShouldListTheRunButNotOpenIt', async ({
  mount,
  page,
}) => {
  const asked = await stub(page);
  const view = await mount(slot, mountAt());
  const hidden = view.getByTestId(ids.agentRunsRow).nth(4);
  await expect(hidden).toContainText("You aren't a member of OPS");
  await expect(hidden.getByTestId(ids.agentRunsOpen)).toHaveCount(0);
  await hidden.click();
  await expect(view.getByTestId(ids.agentRunsDetail)).toHaveCount(0);
  expect(asked).toEqual(['']);
});

test('AgentRuns_WhenSearchedAndFiltered_ShouldAskTheServerAndClearAgain', async ({
  mount,
  page,
}) => {
  const asked = await stub(page);
  const view = await mount(slot, mountAt());
  await expect(view.getByTestId(ids.agentRunsRow)).toHaveCount(5);
  await view.getByTestId(ids.agentRunsKind).selectOption('demo');
  await view.getByTestId(ids.agentRunsState).selectOption('failed');
  await view.getByTestId(ids.agentRunsSearch).fill('nothing');
  await expect(view.getByTestId(ids.agentRunsEmpty)).toHaveText('No runs match.');
  expect(asked.at(-1)).toBe('?words=nothing&mode=demo&state=failed');
  await view.getByTestId(ids.agentRunsClear).click();
  await expect(view.getByTestId(ids.agentRunsRow)).toHaveCount(5);
  await expect(view.getByTestId(ids.agentRunsSearch)).toHaveValue('');
});

test('AgentRuns_WhenThereAreOlderRuns_ShouldAddTheNextPage', async ({ mount, page }) => {
  const asked = await stub(page, { ...agentRunsPage, total: 6, nextBefore: 'r-hidden' });
  const view = await mount(slot, mountAt());
  await view.getByTestId(ids.agentRunsMore).click();
  await expect(view.getByTestId(ids.agentRunsRow)).toHaveCount(6);
  await expect(view.getByTestId(ids.agentRunsMore)).toHaveCount(0);
  expect(asked).toContain('?before=r-hidden');
});

test('AgentRuns_WhenViewRunsIsPressedOnAConnection_ShouldFilterByIt', async ({ mount, page }) => {
  const asked = await stub(page);
  const view = await mount(slot, mountAt());
  await view.getByTestId(ids.agentsViewRuns).click();
  await expect(view.getByTestId(ids.agentRunsConnection)).toHaveValue('c-1');
  await expect.poll(() => asked.at(-1)).toBe('?connectionId=c-1');
});

test('AgentRuns_WhenTheAddressNamesARunNotLoaded_ShouldOpenItAboveTheList', async ({
  mount,
  page,
}) => {
  await stub(page);
  const view = await mount(slot, mountAt('/instance/agents?run=r-ancient'));
  await expect(view.getByTestId(ids.agentRunsDetail)).toHaveAttribute('data-run-id', 'r-ancient');
  await expect(view.getByTestId(ids.agentRunsRow)).toHaveCount(5);
});
