import { act, fireEvent, screen, waitFor, within } from '@testing-library/react-native';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { QueryClient } from '@tanstack/react-query';
import type { ReactElement } from 'react';
import { WorkItemScreen } from '../screens/WorkItemScreen';
import { InboxActionsContext } from '../inbox/InboxActions';
import { InboxSheetsContext } from '../inbox/InboxSheets';
import { links } from '../links';
import { aPending, fakeRunner, type FakeRunner } from '../test-support/actions';
import { aProject } from '../test-support/builders';
import { apiError } from '../test-support/fakeApi';
import { fakeInboxActions, fakeInboxSheets } from '../test-support/inbox';
import { fakeVoice, renderWithVoice } from '../test-support/voiceUi';
import { aFeatureItem, aStoryItem, workItemApi } from '../test-support/workItem';
import { themes } from '../theme';
import { actionId, primitiveIds, uiIds } from '../ui/testIds';
import * as ids from './testIds';
import { WorkItemActionsProvider } from './WorkItemActions';

jest.mock('expo-router', () => ({
  ...jest.requireActual('expo-router'),
  useRouter: () => ({ push: mockPush, back: jest.fn(), canGoBack: () => false }),
}));
const mockPush = jest.fn();

const mockSpec = jest.fn();
jest.mock('./voiceSpec', () => {
  const actual = jest.requireActual('./voiceSpec');
  return {
    ...actual,
    workItemVoiceSpec: (ctx: unknown) => {
      mockSpec(ctx);
      return actual.workItemVoiceSpec(ctx);
    },
  };
});

const projectId = aProject().id;
const BY_KEY = (key: string) => `GET /api/projects/${projectId}/work-items/by-key/${key}`;

interface Rendered {
  actions: ReturnType<typeof fakeInboxActions>;
  sheets: ReturnType<typeof fakeInboxSheets>;
  queryClient: QueryClient;
  runner: FakeRunner;
}

async function open(
  itemKey: string,
  api: ReturnType<typeof workItemApi>,
  scheme: 'light' | 'dark',
  voice = fakeVoice(),
  runner: FakeRunner = fakeRunner(),
): Promise<Rendered> {
  api.install();
  const actions = fakeInboxActions();
  const sheets = fakeInboxSheets();
  const ui: ReactElement = (
    <InboxActionsContext.Provider value={actions}>
      <InboxSheetsContext.Provider value={sheets}>
        <WorkItemActionsProvider>
          <WorkItemScreen projectKey="SHIP" itemKey={itemKey} />
        </WorkItemActionsProvider>
      </InboxSheetsContext.Provider>
    </InboxActionsContext.Provider>
  );
  const rendered = await renderWithVoice(ui, { scheme, voice, runner });
  const { queryClient } = rendered;
  // The asks, states and members reads start with the item: wait for every read to land before the test goes on.
  await waitFor(() => expect(queryClient.isFetching()).toBe(0));
  return { actions, sheets, queryClient, runner };
}

// Test ids in document order, to assert the section order.
function idsInOrder(): string[] {
  const found: string[] = [];
  const walk = (node: unknown): void => {
    if (node === null || typeof node !== 'object') return;
    if (Array.isArray(node)) return node.forEach(walk);
    const n = node as { props?: { testID?: string }; children?: unknown };
    if (typeof n.props?.testID === 'string') found.push(n.props.testID);
    walk(n.children);
  };
  walk(screen.toJSON());
  return found;
}

async function pullDown(): Promise<void> {
  const { refreshControl } = screen.getByTestId(ids.workItemScrollId).props as {
    refreshControl: { props: { onRefresh: () => void } };
  };
  await act(async () => refreshControl.props.onRefresh());
}

describe.each(['light', 'dark'] as const)('Work item screen (%s)', (scheme) => {
  beforeEach(() => mockPush.mockClear());

  // Red when the status line moves below Needs you, or Needs you is not first after it.
  it('renders the feature state: header, status line, Still true, then Needs you first', async () => {
    const feature = aFeatureItem({
      projectId,
      statusVerified: {
        at: '2030-01-01T10:00:00+00:00',
        atLabel: '2h ago',
        stale: false,
        by: null,
        agent: 'Claude Code',
        via: null,
      },
    });
    await open('SHIP-906', workItemApi({}, { projectId, items: [feature] }), scheme);

    expect(await screen.findByTestId(ids.workItemHeaderId)).toBeOnTheScreen();
    expect(screen.getByTestId(ids.workItemTitleId)).toHaveTextContent(feature.title);
    expect(screen.getByTestId(ids.statusTextId)).toHaveTextContent(feature.statusLine);
    expect(screen.getByTestId(ids.statusVerifiedId)).toHaveTextContent('✓ Verified 2h ago');
    expect(screen.getByTestId(ids.statusVerifiedById)).toHaveTextContent('Claude Code (agent)');
    expect(screen.getByTestId(ids.stillTrueId)).toBeOnTheScreen();
    const order = idsInOrder().filter((id) =>
      [
        ids.workItemHeaderId,
        ids.compactProgressId,
        ids.itemActionsRowId,
        ids.statusLineId,
        ids.needsYouSectionId,
        ids.progressSectionId,
        ids.goalDetailsId,
        ids.timelineId,
        primitiveIds.dock,
      ].includes(id),
    );
    expect(order).toEqual([
      ids.workItemHeaderId,
      ids.compactProgressId,
      ids.itemActionsRowId,
      ids.statusLineId,
      ids.needsYouSectionId,
      ids.progressSectionId,
      ids.goalDetailsId,
      ids.timelineId,
      primitiveIds.dock,
    ]);
  });

  // Red when a Story shows the status line or puts Notes before the tasks.
  it('renders the story state: no status line, tasks section before Notes', async () => {
    const story = aStoryItem({ projectId });
    await open('SHIP-921', workItemApi({}, { projectId, items: [story] }), scheme);

    expect(await screen.findByTestId(ids.workItemHeaderId)).toBeOnTheScreen();
    expect(screen.queryByTestId(ids.statusLineId)).toBeNull();
    expect(screen.queryByTestId(ids.stillTrueId)).toBeNull();
    expect(screen.queryByTestId(ids.newStatusId)).toBeNull();
    const order = idsInOrder().filter((id) =>
      [
        ids.workItemHeaderId,
        ids.itemActionsRowId,
        ids.needsYouSectionId,
        ids.storyTasksId,
        ids.acceptanceCriteriaId,
        ids.timelineId,
      ].includes(id),
    );
    expect(order).toEqual([
      ids.workItemHeaderId,
      ids.itemActionsRowId,
      ids.needsYouSectionId,
      ids.storyTasksId,
      ids.acceptanceCriteriaId,
      ids.timelineId,
    ]);
  });

  // Red when the header keeps the state of its first read instead of the cached item.
  it('renders the applied state: the header shows the state from a refetched item', async () => {
    const feature = aFeatureItem({
      projectId,
      state: { id: 's-new', name: 'New', category: 'proposed' },
    });
    const active = { ...feature.state, name: 'Active', category: 'inProgress' as const };
    let reads = 0;
    const api = workItemApi(
      {
        [BY_KEY('SHIP-906')]: (): WorkItemDto => {
          reads += 1;
          return reads === 1 ? feature : { ...feature, state: active };
        },
      },
      { projectId, items: [feature] },
    );
    await open('SHIP-906', api, scheme);
    await screen.findByTestId(ids.workItemHeaderId);
    expect(screen.getByTestId(primitiveIds.statePill)).toHaveTextContent('New');

    await pullDown();

    await waitFor(() =>
      expect(screen.getByTestId(primitiveIds.statePill)).toHaveTextContent('Active'),
    );
  });

  // Red when the screen is hidden or Still true is disabled while the models download, or an "Or say" hint is drawn.
  it('hides the Or say hints in the downloading state', async () => {
    const voice = fakeVoice({
      kind: 'disabled',
      reason: 'downloading',
      permission: 'undetermined',
    });
    const feature = aFeatureItem({ projectId });
    const { actions } = await open(
      'SHIP-906',
      workItemApi({}, { projectId, items: [feature] }),
      scheme,
      voice,
    );

    expect(await screen.findByTestId(ids.statusLineId)).toBeOnTheScreen();
    expect(screen.getByTestId(primitiveIds.dock)).toBeOnTheScreen();
    await fireEvent.press(screen.getByTestId(ids.stillTrueId));
    expect(actions.dispatched.map((d) => d.kind)).toEqual(['stillTrue']);
    expect(screen.queryByText(/^Or say/)).toBeNull();
  });

  // Red when health shows for onTrack, or is hidden for atRisk and blocked.
  it('shows health only when it is at risk or blocked', async () => {
    for (const [health, shown] of [
      ['onTrack', false],
      ['atRisk', true],
      ['blocked', true],
      [null, false],
    ] as const) {
      const feature = aFeatureItem({ projectId, health });
      await open('SHIP-906', workItemApi({}, { projectId, items: [feature] }), scheme);
      expect(await screen.findByTestId(ids.workItemHeaderId)).toBeOnTheScreen();
      expect(screen.queryByTestId(primitiveIds.healthPill) !== null).toBe(shown);
      await screen.unmount();
    }
  });

  // Red when Still true sends revision 0, or the wrong item.
  it('dispatches stillTrue with the item revision when Still true is tapped', async () => {
    const feature = aFeatureItem({ projectId, revision: 7 });
    const { actions } = await open(
      'SHIP-906',
      workItemApi({}, { projectId, items: [feature] }),
      scheme,
    );

    await fireEvent.press(await screen.findByTestId(ids.stillTrueId));

    expect(actions.dispatched).toEqual([
      {
        area: 'inbox',
        projectId,
        itemId: feature.id,
        key: 'SHIP-906',
        kind: 'stillTrue',
        revision: 7,
      },
    ]);
  });

  // Red when the sheet opens in another mode, or without the item's current line.
  it('opens the answer sheet in status mode with the current line', async () => {
    const feature = aFeatureItem({ projectId });
    const { sheets } = await open(
      'SHIP-906',
      workItemApi({}, { projectId, items: [feature] }),
      scheme,
    );

    await fireEvent.press(await screen.findByTestId(ids.newStatusId));

    expect(sheets.calls).toHaveLength(1);
    const call = sheets.calls[0];
    if (call.kind !== 'answer') throw new Error('expected the answer sheet');
    expect(call.request.mode).toBe('status');
    expect(call.request.projectId).toBe(projectId);
    expect(call.request.item.key).toBe('SHIP-906');
    expect(call.request.ask.status?.statusLine).toBe(feature.statusLine);
  });

  // Red when a Feature with no verification shows a Verified chip, or a blank line shows nothing.
  it('shows Not verified yet and No status yet for a Feature never verified', async () => {
    const feature = aFeatureItem({ projectId, statusLine: '', statusVerified: null });
    const { sheets } = await open(
      'SHIP-906',
      workItemApi({}, { projectId, items: [feature] }),
      scheme,
    );

    expect(await screen.findByTestId(ids.statusTextId)).toHaveTextContent('No status yet.');
    expect(screen.getByTestId(ids.statusVerifiedId)).toHaveTextContent('Not verified yet');
    expect(screen.queryByTestId(ids.statusVerifiedById)).toBeNull();
    expect(screen.getByTestId(ids.newStatusId)).toBeOnTheScreen();
    await fireEvent.press(screen.getByTestId(ids.newStatusId));
    expect(sheets.calls).toHaveLength(1);
    const call = sheets.calls[0];
    if (call.kind !== 'answer') throw new Error('expected the answer sheet');
    expect(call.request.mode).toBe('status');
    expect(call.request.ask.status?.statusLine).toBe('');
    expect(call.request.ask.from).toBeNull();
  });

  // Red when the parent tap goes to another key, or a missing owner shows blank.
  it('opens the parent on tap and shows No owner when there is no assignee', async () => {
    const base = aFeatureItem({ projectId });
    const feature = {
      ...base,
      assignee: null,
      parent: { id: 'parent-1', key: 'SHIP-905', type: base.type, title: 'Mobile App' },
    };
    await open('SHIP-906', workItemApi({}, { projectId, items: [feature] }), scheme);

    await fireEvent.press(await screen.findByTestId(ids.workItemParentId));

    expect(mockPush).toHaveBeenCalledWith(links.item('SHIP', 'SHIP-905'));
    expect(screen.getByTestId(ids.workItemOwnerId)).toHaveTextContent('No owner');
  });

  it('shows a stale verification in the warn colour', async () => {
    const feature = aFeatureItem({
      projectId,
      statusVerified: {
        at: '2029-01-01T10:00:00+00:00',
        atLabel: '3 weeks ago',
        stale: true,
        by: null,
        agent: null,
        via: null,
      },
    });
    await open('SHIP-906', workItemApi({}, { projectId, items: [feature] }), scheme);

    const chip = await screen.findByTestId(ids.statusVerifiedId);
    expect(chip).toHaveTextContent('⚠ Verified 3 weeks ago');
    expect(chip).toHaveStyle({ color: themes[scheme].colors.warn });
  });

  // Red when a failed read shows nothing, or Retry does not read again.
  it('shows the error state with Retry when the read fails', async () => {
    const api = workItemApi({}, { projectId });
    api.failNext(BY_KEY('SHIP-906'), { status: 500, body: { code: 'internal_error', error: 'x' } });
    await open('SHIP-906', api, scheme);

    expect(await screen.findByText("Couldn't load SHIP-906.")).toBeOnTheScreen();
    await fireEvent.press(screen.getByTestId(uiIds.errorStateAction));

    expect(await screen.findByTestId(ids.workItemHeaderId)).toBeOnTheScreen();
    expect(screen.queryByTestId(uiIds.errorState)).toBeNull();
  });

  // Red when a 404 shows the error state.
  it('shows the not-found state on a 404', async () => {
    const api = workItemApi({}, { projectId });
    api.failNext(BY_KEY('SHIP-906'), apiError(404, 'not_found', 'No such item.'));
    await open('SHIP-906', api, scheme);

    expect(await screen.findByText("SHIP-906 isn't in this project.")).toBeOnTheScreen();
    expect(screen.queryByTestId(uiIds.errorState)).toBeNull();
  });

  // Red when the pull down does not refetch the item.
  it('refetches on pull down', async () => {
    const api = workItemApi({}, { projectId });
    await open('SHIP-906', api, scheme);
    await screen.findByTestId(ids.workItemHeaderId);
    expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(1);

    await pullDown();

    expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(2);
  });

  // SHIP-1325. Red when the provider refreshes only on pull down, or also for a change already settled when it mounted.
  it('reads the item again when a change to it is sent or refused, and not for one settled before', async () => {
    const item = aFeatureItem({ projectId });
    const api = workItemApi({}, { projectId, items: [item] });
    const setState = (id: string, state: 'undo' | 'sent' | 'failed') =>
      aPending({
        id,
        batchId: `batch-${id}`,
        state,
        action: stateChange(item),
      });
    // A change already sent before the screen mounts (kept from before a restart): it reads nothing again.
    const seeded = fakeRunner();
    seeded.setPending([setState('seed', 'sent')]);
    const { runner } = await open('SHIP-906', api, scheme, fakeVoice(), seeded);
    await screen.findByTestId(ids.workItemHeaderId);
    expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(1);

    await act(async () => runner.setPending([setState('seed', 'sent'), setState('a', 'undo')]));
    await act(async () => runner.setPending([setState('seed', 'sent'), setState('a', 'sent')]));
    await waitFor(() => expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(2));

    await act(async () =>
      runner.setPending([setState('seed', 'sent'), setState('a', 'sent'), setState('b', 'failed')]),
    );
    await waitFor(() => expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(3));
  });

  // SHIP-1335. Red when each change in a batch invalidates on its own, so one item is read once per change.
  it('reads the item once when a batch of changes to it settles together', async () => {
    const item = aFeatureItem({ projectId });
    const api = workItemApi({}, { projectId, items: [item] });
    const sent = (id: string) =>
      aPending({ id, batchId: 'batch-1', state: 'sent', action: stateChange(item) });
    const { runner, queryClient } = await open('SHIP-906', api, scheme);
    await screen.findByTestId(ids.workItemHeaderId);
    expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(1);

    await act(async () => runner.setPending([sent('a'), sent('b'), sent('c')]));
    await waitFor(() => expect(queryClient.isFetching()).toBe(0));

    expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(2);
  });

  // SHIP-1335. Red when a refusal is remembered after a Retry, so the same change refused again reads nothing.
  it('reads the item again when a change is refused, retried and refused again', async () => {
    const item = aFeatureItem({ projectId });
    const api = workItemApi({}, { projectId, items: [item] });
    const change = (state: 'queued' | 'failed') =>
      aPending({ id: 'a', state, retryable: true, action: stateChange(item) });
    const { runner, queryClient } = await open('SHIP-906', api, scheme);
    await screen.findByTestId(ids.workItemHeaderId);

    await act(async () => runner.setPending([change('failed')]));
    await waitFor(() => expect(queryClient.isFetching()).toBe(0));
    expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(2);

    await act(async () => runner.setPending([change('queued')]));
    await act(async () => runner.setPending([change('failed')]));
    await waitFor(() => expect(queryClient.isFetching()).toBe(0));
    expect(api.callsTo(BY_KEY('SHIP-906'))).toHaveLength(3);
  });

  // SHIP-1325 (voice D18: a banner on the item). Red when a refused change shows nowhere, without the runner's reason,
  // or offers Retry for a send the runner won't repeat.
  it('shows a refused change with the runner reason, Dismiss when final and Retry when it can be sent again', async () => {
    const item = aFeatureItem({ projectId });
    const api = workItemApi({}, { projectId, items: [item] });
    const { runner } = await open('SHIP-906', api, scheme);
    await screen.findByTestId(ids.workItemHeaderId);
    expect(screen.queryByTestId(ids.refusedChangesId)).toBeNull();

    await act(async () =>
      runner.setPending([
        aPending({
          id: 'conflict',
          state: 'failed',
          failure: 'conflict',
          error: 'Changed on the server. Open SHIP-906 to check.',
          action: stateChange(item),
        }),
        aPending({
          id: 'offline',
          batchId: 'batch-2',
          state: 'failed',
          failure: 'network',
          retryable: true,
          error: 'No answer from ShipLean.',
          action: stateChange(item),
        }),
        aPending({ id: 'voice', origin: 'voice', state: 'failed', action: stateChange(item) }),
      ]),
    );

    const conflict = screen.getByTestId(ids.refusedChangeId('conflict'));
    expect(
      within(conflict).getByText(
        "Didn't send “State: New → Active”. Changed on the server. Open SHIP-906 to check.",
      ),
    ).toBeOnTheScreen();
    expect(screen.getByTestId(actionId(ids.refusedChangeId('conflict')))).toHaveTextContent(
      'Dismiss',
    );
    expect(screen.getByTestId(actionId(ids.refusedChangeId('offline')))).toHaveTextContent('Retry');
    expect(screen.queryByTestId(ids.refusedChangeId('voice'))).toBeNull();
    await fireEvent.press(screen.getByTestId(actionId(ids.refusedChangeId('offline'))));
    expect(runner.retried).toEqual(['offline']);
    await fireEvent.press(screen.getByTestId(actionId(ids.refusedChangeId('conflict'))));
    expect(screen.queryByTestId(ids.refusedChangeId('conflict'))).toBeNull();
  });
});

function stateChange(item: WorkItemDto) {
  return {
    area: 'workItem' as const,
    projectId: item.projectId,
    itemId: item.id,
    key: item.key,
    kind: 'setState' as const,
    revision: item.revision,
    stateId: 's-active',
    stateName: 'Active',
    fromStateId: 's-new',
    fromStateName: 'New',
  };
}

describe('Work item screen progress and the sprints setting', () => {
  it('WorkItemScreen_WhenSprintsOff_ShouldShowDoneInProgressAndNotStarted', async () => {
    const feature = aFeatureItem({
      projectId,
      rollups: [
        { type: 'story', open: 5, closed: 1, inCurrentSprint: 2, inOtherSprint: 1, inProgress: 3 },
      ],
    });
    const api = workItemApi(
      { 'GET /api/projects': [aProject({ sprintsEnabled: false })] },
      { projectId, items: [feature] },
    );
    await open('SHIP-906', api, 'light');

    expect(await screen.findByTestId(ids.progressLegendId('done'))).toHaveTextContent('Done 1');
    expect(screen.getByTestId(ids.progressLegendId('inProgress'))).toHaveTextContent(
      'In progress 3',
    );
    expect(screen.getByTestId(ids.progressLegendId('notStarted'))).toHaveTextContent(
      'Not started 2',
    );
    for (const part of ['current', 'other', 'notPlanned'] as const)
      expect(screen.queryByTestId(ids.progressLegendId(part))).toBeNull();
    // The header's bar and the card's.
    expect(screen.getAllByTestId(primitiveIds.progressStarted)).toHaveLength(2);
    expect(screen.queryByTestId(primitiveIds.progressCurrent)).toBeNull();
    expect(mockSpec.mock.calls.at(-1)![0]).toMatchObject({ sprintsOn: false });
  });
});
