import { expect, test } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../testIds';
import type { AgentConnectionDto, AgentConnectionIssuedDto, AgentConnectionPut } from './model';
import { InstanceAgents } from './InstanceAgents';

interface Routable {
  route(
    url: string,
    handler: (route: {
      request(): { method(): string; url(): string; postDataJSON(): unknown };
      fulfill(response: { json?: unknown; status?: number }): Promise<void>;
    }) => Promise<void>,
  ): Promise<unknown>;
}

const relay: AgentConnectionDto = {
  id: 'c-1',
  type: 'linear-compatible',
  name: 'Home relay',
  receiverUrl: 'https://relay.example.com/hook',
  signingSecretLast4: 'a1b2',
  callbackTokenLast4: 'c3d4',
  createdAt: '2026-10-28T09:00:00Z',
  updatedAt: '2026-10-28T09:00:00Z',
  archivedAt: null,
};

const cursor: AgentConnectionDto = {
  ...relay,
  id: 'c-2',
  type: 'cursor-cloud',
  name: 'Cursor · eu-build pool',
  receiverUrl: 'https://api.cursor.com',
  cursor: {
    apiOrigin: 'https://api.cursor.com',
    auth: 'serviceAccount',
    pool: 'eu-build',
    defaultModel: 'claude-4.6-sonnet',
    agentOrigin: null,
    autoCreatePr: true,
    demoCapable: false,
    maxLiveSessionsPerProject: 5,
  },
  apiKeyLast4: '7f3a',
};

const models = [
  { id: 'claude-4.6-sonnet', name: 'Sonnet' },
  { id: 'composer-2', name: 'Composer' },
];

interface Stubbed {
  bodies: AgentConnectionPut[];
}

// A server holding the list. `refuse` makes create and edit answer with a validation error blaming a field.
const stub = async (
  page: Routable,
  start: AgentConnectionDto[],
  refuse?: { field: string; error: string },
  testAnswer?: unknown,
): Promise<Stubbed> => {
  let list = start;
  const seen: Stubbed = { bodies: [] };
  await page.route('**/api/instance/agent-connections**', async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname.replace('/api/instance/agent-connections', '');
    if (request.method() === 'GET' && path === '') return route.fulfill({ json: list });
    if (path.endsWith('/health'))
      return route.fulfill({
        json: {
          lastDeliveredAt: '2026-12-20T10:00:00Z',
          lastDeliveredLabel: '12 minutes ago',
          failedLast24h: 0,
          lastFailedAt: null,
          lastFailedLabel: null,
          lastError: null,
        },
      });
    if (path.endsWith('/cursor-models')) return route.fulfill({ json: models });
    if (path.endsWith('/test')) return route.fulfill({ json: testAnswer });
    const body = request.postDataJSON() as AgentConnectionPut;
    seen.bodies.push(body);
    if (refuse) return route.fulfill({ status: 400, json: { code: 'validation', ...refuse } });
    if (path === '') {
      const made: AgentConnectionDto = {
        ...cursor,
        id: 'c-new',
        name: body.name,
        cursor: body.cursor ?? null,
        apiKeyLast4: (body.apiKey ?? '').slice(-4),
      };
      list = [...list, made];
      const issued: AgentConnectionIssuedDto = {
        connection: made,
        signingSecret: null,
        callbackToken: null,
      };
      return route.fulfill({ json: issued });
    }
    const id = path.split('/')[1];
    const updated = {
      ...(list.find((c) => c.id === id) ?? cursor),
      name: body.name,
      cursor: body.cursor ?? null,
    };
    list = list.map((c) => (c.id === id ? updated : c));
    return route.fulfill({ json: updated });
  });
  return seen;
};

test('ConnectionForm_WhenCursorPicked_ShouldShowItsFieldsAndDisableTheModelUntilSaved', async ({
  mount,
  page,
}) => {
  await stub(page, []);
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsAdd).click();
  await expect(view.getByTestId(ids.agentsFormUrl)).toBeVisible();
  await expect(view.getByTestId(ids.agentsFormKey)).toHaveCount(0);

  await view.getByTestId(ids.agentsTypeCursor).check();

  await expect(view.getByTestId(ids.agentsFormUrl)).toHaveCount(0);
  await expect(view.getByTestId(ids.agentsFormKey)).toBeVisible();
  await expect(view.getByTestId(ids.agentsFormAuthPerson)).toBeChecked();
  await expect(view.getByTestId(ids.agentsFormPool)).toBeVisible();
  await expect(view.getByTestId(ids.agentsFormModel)).toBeDisabled();
  await expect(view.getByTestId(ids.agentsFormAgentOrigin)).toBeVisible();
  await expect(view.getByTestId(ids.agentsFormAutoPr)).toBeChecked();
  await expect(view.getByTestId(ids.agentsFormDemo)).not.toBeChecked();
  await expect(view.getByTestId(ids.agentsFormMaxLive)).toHaveValue('5');
  await expect(view.getByTestId(ids.agentsFormSave)).toBeDisabled();
});

test('ConnectionForm_WhenCursorAdded_ShouldSendTheKeyAndSettingsAndShowTheRow', async ({
  mount,
  page,
}) => {
  const seen = await stub(page, [relay]);
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsAdd).click();
  await view.getByTestId(ids.agentsTypeCursor).check();
  await view.getByTestId(ids.agentsFormName).fill('Cursor · eu-build pool');
  await view.getByTestId(ids.agentsFormKey).fill('key_0123456789abcdef');
  await view.getByTestId(ids.agentsFormPool).fill(' eu-build ');
  await view.getByTestId(ids.agentsFormMaxLive).fill('3');
  await view.getByTestId(ids.agentsFormSave).click();

  await expect(view.getByTestId(ids.agentsTypeBadge)).toHaveText('Cursor');
  expect(seen.bodies).toEqual([
    {
      name: 'Cursor · eu-build pool',
      type: 'cursor-cloud',
      receiverUrl: 'https://api.cursor.com',
      cursor: {
        apiOrigin: 'https://api.cursor.com',
        auth: 'serviceAccount',
        pool: 'eu-build',
        defaultModel: null,
        agentOrigin: null,
        autoCreatePr: true,
        demoCapable: false,
        maxLiveSessionsPerProject: 3,
      },
      apiKey: 'key_0123456789abcdef',
    },
  ]);
  // A Cursor key is typed by the admin, so there is nothing to show once.
  await expect(page.getByTestId(ids.agentsShownOnce)).toHaveCount(0);
});

test('ConnectionForm_WhenCursorRefusesTheKey_ShouldShowTheReasonUnderTheKeyField', async ({
  mount,
  page,
}) => {
  const reason =
    "Cursor refused this key: it has no agent scope. Create one with the agent scope in Cursor's team settings.";
  await stub(page, [], { field: 'apiKey', error: reason });
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsAdd).click();
  await view.getByTestId(ids.agentsTypeCursor).check();
  await view.getByTestId(ids.agentsFormName).fill('Cursor');
  await view.getByTestId(ids.agentsFormKey).fill('key_0123456789abcdef');
  await view.getByTestId(ids.agentsFormSave).click();

  await expect(view.getByTestId(ids.agentsFieldError)).toHaveText(reason);
  await expect(view.getByTestId(ids.agentsActionError)).toHaveCount(0);
});

test('ConnectionForm_WhenServerBlamesAnotherField_ShouldShowItUnderThatField', async ({
  mount,
  page,
}) => {
  await stub(page, [], {
    field: 'cursor.maxLiveSessionsPerProject',
    error: 'Max live sessions per project must be from 1 to 50.',
  });
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsAdd).click();
  await view.getByTestId(ids.agentsTypeCursor).check();
  await view.getByTestId(ids.agentsFormName).fill('Cursor');
  await view.getByTestId(ids.agentsFormKey).fill('key_0123456789abcdef');
  await view.getByTestId(ids.agentsFormMaxLive).fill('99');
  await view.getByTestId(ids.agentsFormSave).click();

  await expect(view.getByTestId(ids.agentsFieldError)).toHaveText(
    'Max live sessions per project must be from 1 to 50.',
  );
});

test('ConnectionRow_WhenCursor_ShouldShowTypePoolKeyEndingAndNoRegenerateButtons', async ({
  mount,
  page,
}) => {
  await stub(page, [
    relay,
    cursor,
    { ...cursor, id: 'c-3', name: 'Cursor · no pool', cursor: { ...cursor.cursor!, pool: null } },
  ]);
  const view = await mount(<InstanceAgents />);
  const rows = view.getByTestId(ids.agentsRow);
  await expect(rows).toHaveCount(3);
  const named = (name: string) =>
    rows.filter({ has: page.getByTestId(ids.agentsName).filter({ hasText: name }) });
  const row = named('Cursor · eu-build pool');
  const noPool = named('Cursor · no pool');
  const relayRow = named('Home relay');

  await expect(row.getByTestId(ids.agentsTypeBadge)).toHaveText('Cursor');
  await expect(row.getByTestId(ids.agentsEndpoint)).toHaveText('api.cursor.com · pool eu-build');
  await expect(row.getByTestId(ids.agentsApiKeyLast4)).toHaveText('•••• 7f3a');
  await expect(row.getByTestId(ids.agentsRunsAs)).toHaveText('Runs as the person who starts it');
  await expect(row.getByTestId(ids.agentsLimit)).toHaveText('Up to 5 live per project');
  await expect(row.getByTestId(ids.agentsModel)).toHaveText('claude-4.6-sonnet');
  await expect(row.getByTestId(ids.agentsConnectionHealth)).toContainText(
    'Last agent started 12 minutes ago',
  );
  await expect(row.getByTestId(ids.agentsRegenerateSecret)).toHaveCount(0);
  await expect(row.getByTestId(ids.agentsRegenerateToken)).toHaveCount(0);
  await expect(row.getByTestId(ids.agentsEdit)).toBeVisible();
  await expect(noPool.getByTestId(ids.agentsEndpoint)).toHaveText('api.cursor.com · Cursor cloud');
  await expect(relayRow.getByTestId(ids.agentsRegenerateSecret)).toBeVisible();
  await expect(relayRow.getByTestId(ids.agentsTypeBadge)).toHaveCount(0);
  await expect(relayRow.getByTestId(ids.agentsConnectionHealth)).toContainText(
    'Last delivered 12 minutes ago',
  );
});

test('ConnectionForm_WhenMaxLiveIsCleared_ShouldKeepItEmptyUntilSubmitted', async ({
  mount,
  page,
}) => {
  const seen = await stub(page, []);
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsAdd).click();
  await view.getByTestId(ids.agentsTypeCursor).check();
  await view.getByTestId(ids.agentsFormName).fill('Cursor');
  await view.getByTestId(ids.agentsFormKey).fill('key_0123456789abcdef');
  await view.getByTestId(ids.agentsFormMaxLive).fill('');
  await expect(view.getByTestId(ids.agentsFormMaxLive)).toHaveValue('');
  await view.getByTestId(ids.agentsFormMaxLive).fill('12');
  await view.getByTestId(ids.agentsFormSave).click();
  await expect(view.getByTestId(ids.agentsTypeBadge)).toBeVisible();
  expect(seen.bodies[0].cursor?.maxLiveSessionsPerProject).toBe(12);
});

test('ConnectionForm_WhenEditingCursor_ShouldKeepTheSavedKeyUnlessAReplacementIsTyped', async ({
  mount,
  page,
}) => {
  const seen = await stub(page, [cursor]);
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsEdit).click();

  await expect(view.getByTestId(ids.agentsFormKeySaved)).toHaveText('•••• 7f3a');
  await expect(view.getByTestId(ids.agentsFormKey)).toHaveCount(0);
  await expect(view.getByTestId(ids.agentsTypeCursor)).toHaveCount(0);
  await expect(view.getByTestId(ids.agentsFormModel)).toBeEnabled();
  await expect(view.getByTestId(ids.agentsFormModel).locator('option')).toHaveText([
    "Cursor's default",
    'claude-4.6-sonnet',
    'composer-2',
  ]);
  await view.getByTestId(ids.agentsFormModel).selectOption('composer-2');
  await view.getByTestId(ids.agentsFormSave).click();
  await expect(view.getByTestId(ids.agentsFormSave)).toHaveCount(0);
  expect(seen.bodies.map((b) => b.apiKey)).toEqual([null]);
  expect(seen.bodies[0].cursor?.defaultModel).toBe('composer-2');

  await view.getByTestId(ids.agentsEdit).click();
  await view.getByTestId(ids.agentsFormKeyReplace).click();
  await view.getByTestId(ids.agentsFormKey).fill('key_newnewnewnew9999');
  await view.getByTestId(ids.agentsFormSave).click();
  await expect(view.getByTestId(ids.agentsFormSave)).toHaveCount(0);
  expect(seen.bodies.map((b) => b.apiKey)).toEqual([null, 'key_newnewnewnew9999']);
});

test('ConnectionHealth_WhenCursorRefusesTheToken_ShouldShowItsReasonInRed', async ({
  mount,
  page,
}) => {
  const reason = "Cursor won't issue a token for you: you are not a member of the Cursor team.";
  await stub(page, [cursor], undefined, {
    reached: false,
    httpStatus: 403,
    error: reason,
    durationMs: 120,
  });
  const view = await mount(<InstanceAgents />);
  await view.getByTestId(ids.agentsConnectionTest).click();

  const result = view.getByTestId(ids.agentsConnectionTestResult);
  await expect(result).toHaveText(reason);
  await expect(result).toHaveAttribute('role', 'alert');
});
