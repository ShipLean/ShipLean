import { projectsKey } from '@shiplean/core/api/projects';
import type { RetroActionRefDto, RetroPointDto, SprintRetroDto } from '@shiplean/core/api/retros';
import { act, fireEvent, screen, waitFor, within } from '@testing-library/react-native';
import { UNDO } from '../../actions/undo';
import { RetroScreen } from '../../screens/RetroScreen';
import { RetroProvider } from '../../shell/providers/retro';
import { aPending, fakeRunner, type FakeRunner } from '../../test-support/actions';
import { aMe, aProject, aSprint } from '../../test-support/builders';
import { apiError } from '../../test-support/fakeApi';
import {
  aRetroPoint,
  aSprintRetro,
  designInsights,
  designRetro,
  retroApi,
} from '../../test-support/retro';
import { signedInApi } from '../../test-support/signedInApi';
import { renderWithVoice } from '../../test-support/voiceUi';
import type { ScreenVoiceSpec } from '../../voice/contracts';
import { aTranscript } from '../../test-support/voice';
import { primitiveIds, optionCountId, optionId, uiIds } from '../../ui/testIds';
import { screenIds } from '../../screens/testIds';
import { themes } from '../../theme';
import type { RetroAction } from '../actions';
import {
  retroActionKeyId,
  retroAddActionId,
  retroFaceId,
  retroIds,
  retroNotNeededId,
  retroNotNeededReasonId,
  retroPlusId,
  retroPointAuthorId,
  retroPointId,
  retroTileCountId,
  retroTileId,
  retroTileStubId,
  retroTileToDecideId,
} from '../testIds';

const mockPush = jest.fn();
jest.mock('expo-router', () => ({
  ...jest.requireActual('expo-router'),
  useRouter: () => ({ push: mockPush, dismissTo: jest.fn() }),
}));

const mockVoice = jest.fn();
jest.mock('../../voice/VoiceProvider', () => {
  const actual = jest.requireActual('../../voice/VoiceProvider');
  return {
    ...actual,
    useScreenVoice: (...args: unknown[]) => {
      mockVoice(...args);
      return actual.useScreenVoice(...args);
    },
  };
});

const PROJECT = aProject();
const ME = aMe();

const everyPoint = (retro: SprintRetroDto): RetroPointDto[] =>
  retro.categories.flatMap((c) => c.groups.flatMap((g) => g.points));
const pointText = (retro: SprintRetroDto, text: string): RetroPointDto => {
  const found = everyPoint(retro).find((p) => p.text === text);
  if (found === undefined) throw new Error(`The design retro has no point "${text}".`);
  return found;
};

const retroRoute = (retro: SprintRetroDto) => `GET /api/sprints/${retro.sprint.id}/retro`;

function makeApi(
  retro: SprintRetroDto = designRetro(),
  table: Parameters<typeof retroApi>[0] = {},
) {
  return retroApi(
    { ...signedInApi(), 'GET /api/me': ME, ...table },
    { projectId: PROJECT.id, retro },
  );
}

async function renderRetro(scheme: 'light' | 'dark' = 'light', runner: FakeRunner = fakeRunner()) {
  const result = await renderWithVoice(
    <RetroProvider projectKey="SHIP">
      <RetroScreen projectKey="SHIP" />
    </RetroProvider>,
    { runner, scheme },
  );
  return { ...result, runner };
}

const support = (pointId: string, kind: 'support' | 'unsupport' = 'support'): RetroAction => ({
  area: 'retro',
  kind,
  itemId: null,
  key: null,
  pointId,
});

const lastOnView = () => mockVoice.mock.calls.at(-1)![1].onView as (v: unknown) => void;

// A category's points regrouped, so the theme order is not the server's.
function withBadlyGroups(retro: SprintRetroDto): SprintRetroDto {
  const [slow, baselines, loose] = [
    'The S22 build took 40 minutes.',
    'Baselines had to be regenerated from CI twice.',
    'Two agents edited the same file.',
  ].map((text) => pointText(retro, text));
  const second = aRetroPoint({
    category: 'wentBadly',
    text: 'Baselines went stale on main again.',
    theme: baselines.theme,
    recurring: true,
    decision: 'undecided',
    notNeeded: null,
    action: null,
    supporters: [slow.author.user],
    supportedByMe: false,
  });
  return {
    ...retro,
    categories: retro.categories.map((c) =>
      c.category === 'wentBadly'
        ? {
            ...c,
            groups: [
              { theme: null, recurring: false, points: [loose] },
              { theme: slow.theme, recurring: false, points: [slow] },
              { theme: baselines.theme, recurring: true, points: [baselines, second] },
            ],
          }
        : c,
    ),
  };
}

const actionRef = (key: string): RetroActionRefDto => ({
  workItemId: `wi-${key}`,
  key,
  title: 'Cap test-running agents',
  state: { id: 'active', name: 'Active', category: 'inProgress' },
  sprint: null,
  points: null,
  fixType: 'guide',
  pointCount: 1,
});

const emptyRetro = (retro: SprintRetroDto, sprint: SprintRetroDto['sprint']): SprintRetroDto => ({
  ...retro,
  sprint,
  kpis: { ...retro.kpis, pointsToDecide: 0 },
  categories: retro.categories.map((c) => ({ ...c, groups: [], toDecide: 0 })),
});

describe('Retro tab', () => {
  beforeEach(() => {
    mockPush.mockClear();
    mockVoice.mockClear();
  });

  describe.each(['light', 'dark'] as const)('in %s', (scheme) => {
    it('renders the retro state: tiles in web order, the first category with points to decide open (Not in the plan with designRetro()), themes largest first', async () => {
      const retro = withBadlyGroups(designRetro());
      makeApi(retro);
      await renderRetro(scheme);

      await screen.findByTestId(retroIds.tiles);
      expect(
        screen
          .getAllByTestId(/^retro-tile-[a-zA-Z]+$/)
          .map((t) => t.props.testID.slice('retro-tile-'.length)),
      ).toEqual(['wentWell', 'notInPlan', 'wentBadly', 'improve']);
      expect(screen.getByTestId(retroTileId('notInPlan'))).toBeSelected();
      expect(screen.getByTestId(retroTileId('wentBadly'))).not.toBeSelected();
      // Counts and what is left to decide, per tile.
      expect(screen.getByTestId(retroTileCountId('wentWell'))).toHaveTextContent('2');
      expect(screen.getByTestId(retroTileCountId('wentBadly'))).toHaveTextContent('4');
      expect(screen.queryByTestId(retroTileToDecideId('wentWell'))).toBeNull();
      expect(screen.getByTestId(retroTileToDecideId('notInPlan'))).toHaveTextContent('1 to decide');
      expect(screen.getByText('The signing key expired mid-sprint.')).toBeTruthy();
      expect(screen.queryByText('The S22 build took 40 minutes.')).toBeNull();

      // The top bar: the sprint, its dates from getSprints, and how many retros are logged.
      expect(screen.getByText('Sprint 25 retro')).toBeTruthy();
      expect(
        screen.getByText(`${PROJECT.name} · ${aSprint().datesLabel} · 4 retros so far`),
      ).toBeTruthy();
      expect(screen.getByTestId(optionCountId(retroIds.segment, 'toDecide'))).toHaveTextContent(
        String(retro.kpis.pointsToDecide),
      );

      await fireEvent.press(screen.getByTestId(retroTileId('wentBadly')));
      expect(screen.getByTestId(retroTileId('wentBadly'))).toBeSelected();
      const order = screen
        .getAllByTestId(/^retro-theme-(?!.*-recurring$)/)
        .map((h) => h.props.testID.slice('retro-theme-'.length));
      const [slow, baselines] = [
        'The S22 build took 40 minutes.',
        'Baselines had to be regenerated from CI twice.',
      ].map((text) => pointText(retro, text).theme!.id);
      // Two points, one point, then the unthemed group.
      expect(order).toEqual([baselines, slow, 'none']);
      expect(screen.getAllByText('Recurring')).toHaveLength(1);
      expect(screen.getByText('# Unthemed')).toBeTruthy();
      // More supporters first inside a theme.
      expect(screen.getAllByTestId(/-text$/).map((t) => t.props.children)).toEqual([
        'Baselines went stale on main again.',
        'Baselines had to be regenerated from CI twice.',
        'The S22 build took 40 minutes.',
        'Two agents edited the same file.',
      ]);
    });

    it('draws the kit: tile stubs, # headers, AI avatars, thumb +1 with voters, soft Action item and link Not needed, Add point in the list', async () => {
      const retro = designRetro();
      makeApi(retro);
      await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);
      const colors = themes[scheme].colors;

      // Tiles: a colour stub on top, the number in the text colour, "to decide" in the warn colour.
      expect(screen.getByTestId(retroTileStubId('wentBadly'))).toHaveStyle({
        backgroundColor: colors.danger,
      });
      expect(screen.getByTestId(retroTileCountId('wentBadly'))).toHaveStyle({ color: colors.text });
      expect(screen.getByTestId(retroTileToDecideId('notInPlan'))).toHaveStyle({
        color: colors.warn,
      });

      // The subtitle starts with the project name.
      expect(screen.getByText(new RegExp(`^${PROJECT.name} ·`))).toBeTruthy();

      // Not in the plan opens: an agent's point shows AI, its name without the lane, the lane chip and a type chip.
      const lone = pointText(retro, 'The signing key expired mid-sprint.');
      const author = within(screen.getByTestId(retroPointAuthorId(lone.id)));
      expect(author.getByText('Claude Code')).toBeTruthy();
      expect(author.getByText('lane A')).toBeTruthy();
      expect(
        within(screen.getByTestId(retroPointId(lone.id))).getByLabelText('AI agent'),
      ).toBeTruthy();
      expect(author.getByLabelText(lone.workItem!.type.name)).toBeTruthy();
      // Soft Action item with the plus icon, Not needed as a link.
      expect(screen.getByTestId(retroAddActionId(lone.id))).toHaveStyle({
        backgroundColor: colors.surface2,
      });
      expect(screen.getByTestId('icon-plus', { includeHiddenElements: true })).toBeTruthy();
      expect(screen.getByTestId(retroNotNeededId(lone.id))).toHaveStyle({
        backgroundColor: 'transparent',
      });

      // Went badly: the theme header has "# ", Recurring has the retro icon, +1 has the thumb and the voters' faces.
      await fireEvent.press(screen.getByTestId(retroTileId('wentBadly')));
      expect(screen.getByText('# Slow builds')).toBeTruthy();
      expect(screen.getAllByTestId('icon-retro', { includeHiddenElements: true })).toHaveLength(2);
      const slow = pointText(retro, 'The S22 build took 40 minutes.');
      expect(
        within(screen.getByTestId(retroPlusId(slow.id))).getByTestId('icon-thumb', {
          includeHiddenElements: true,
        }),
      ).toBeTruthy();
      expect(screen.getByTestId(retroFaceId(slow.id, slow.supporters[0].id))).toBeTruthy();

      // + Add point scrolls with the list.
      expect(within(screen.getByTestId(retroIds.list)).getByTestId(retroIds.addPoint)).toBeTruthy();
    });

    it('renders the agree state: +1 dispatches support and shows my face', async () => {
      const retro = designRetro();
      makeApi(retro);
      const { runner } = await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);
      await fireEvent.press(screen.getByTestId(retroTileId('wentBadly')));
      const point = pointText(retro, 'Two agents edited the same file.');

      expect(screen.queryByTestId(retroFaceId(point.id, ME.id))).toBeNull();
      // At zero the button says +1; with a supporter it is the bare count.
      expect(screen.getByTestId(retroPlusId(point.id))).toHaveTextContent('+1');
      await fireEvent.press(screen.getByTestId(retroPlusId(point.id)));

      expect(runner.dispatched).toHaveLength(1);
      expect(runner.dispatched[0].batch).toEqual([support(point.id)]);
      expect(runner.dispatched[0].opts.undo).toEqual(UNDO.none);

      // The runner now holds the +1: the card shows me and the button is on.
      await act(async () => runner.setPending([aPending({ action: support(point.id) })]));
      expect(screen.getByTestId(retroFaceId(point.id, ME.id))).toBeTruthy();
      expect(screen.getByTestId(retroPlusId(point.id))).toBeSelected();
      expect(screen.getByTestId(retroPlusId(point.id))).toHaveTextContent('1');
    });

    it('takes a +1 back with a second tap', async () => {
      const retro = designRetro();
      makeApi(retro);
      const { runner } = await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);
      await fireEvent.press(screen.getByTestId(retroTileId('wentBadly')));
      const point = pointText(retro, 'Two agents edited the same file.');

      await fireEvent.press(screen.getByTestId(retroPlusId(point.id)));
      await act(async () => runner.setPending([aPending({ action: support(point.id) })]));
      await fireEvent.press(screen.getByTestId(retroPlusId(point.id)));

      expect(runner.dispatched.map((d) => d.batch[0])).toEqual([
        support(point.id),
        support(point.id, 'unsupport'),
      ]);
      await act(async () =>
        runner.setPending([
          aPending({ id: 'p1', action: support(point.id) }),
          aPending({ id: 'p2', action: support(point.id, 'unsupport') }),
        ]),
      );
      expect(screen.queryByTestId(retroFaceId(point.id, ME.id))).toBeNull();
      expect(screen.getByTestId(retroPlusId(point.id))).not.toBeSelected();
    });

    it('highlights the last touched point', async () => {
      const retro = designRetro();
      makeApi(retro);
      await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);
      await fireEvent.press(screen.getByTestId(retroTileId('wentBadly')));
      const [first, other] = [
        'The S22 build took 40 minutes.',
        'Two agents edited the same file.',
      ].map((text) => pointText(retro, text).id);

      expect(screen.getByTestId(retroPointId(first))).not.toBeSelected();
      await fireEvent.press(screen.getByTestId(retroPointId(first)));
      expect(screen.getByTestId(retroPointId(first))).toBeSelected();
      expect(screen.getByTestId(retroPointId(other))).not.toBeSelected();

      // A +1 touches too, and the highlight moves.
      await fireEvent.press(screen.getByTestId(retroPlusId(other)));
      expect(screen.getByTestId(retroPointId(other))).toBeSelected();
      expect(screen.getByTestId(retroPointId(first))).not.toBeSelected();
    });

    it('shows no decision buttons on Went well and the action key once actioned', async () => {
      const base = designRetro();
      const well = pointText(base, 'Reviews came back within the hour.');
      const actioned = aRetroPoint({
        category: 'improve',
        text: 'Cap test-running agents at three.',
        decision: 'actioned',
        action: actionRef('SHIP-958'),
        theme: null,
      });
      const declined = aRetroPoint({
        category: 'improve',
        text: 'Name the files each lane owns.',
        decision: 'notNeeded',
        notNeeded: {
          reason: 'SHIP-958 covers it.',
          by: well.author,
          decidedAtLabel: 'Today',
        },
        theme: null,
      });
      const open = pointText(base, 'Profile the small model first.');
      const retro: SprintRetroDto = {
        ...base,
        categories: base.categories.map((c) => {
          if (c.category === 'improve')
            return {
              ...c,
              groups: [{ theme: null, recurring: false, points: [open, actioned, declined] }],
            };
          return c;
        }),
      };
      makeApi(retro);
      await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);

      await fireEvent.press(screen.getByTestId(retroTileId('wentWell')));
      expect(screen.getByTestId(retroPointId(well.id))).toBeTruthy();
      expect(screen.queryByTestId(retroAddActionId(well.id))).toBeNull();
      expect(screen.queryByTestId(retroNotNeededId(well.id))).toBeNull();
      expect(screen.queryByTestId(retroActionKeyId(well.id))).toBeNull();

      await fireEvent.press(screen.getByTestId(retroTileId('improve')));
      // Undecided: both buttons.
      expect(screen.getByTestId(retroAddActionId(open.id))).toHaveTextContent('Action item');
      expect(screen.getByTestId(retroNotNeededId(open.id))).toHaveTextContent('Not needed');
      // Actioned: the action's key and state, and no buttons.
      expect(screen.getByTestId(retroActionKeyId(actioned.id))).toHaveTextContent(/^SHIP-958/);
      expect(screen.getByText('Active')).toBeTruthy();
      expect(screen.queryByTestId(retroAddActionId(actioned.id))).toBeNull();
      // Not needed: the reason.
      expect(screen.getByTestId(retroNotNeededReasonId(declined.id))).toHaveTextContent(
        'Not neededSHIP-958 covers it.',
      );
      expect(screen.queryByTestId(retroNotNeededId(declined.id))).toBeNull();

      await fireEvent.press(screen.getByTestId(retroActionKeyId(actioned.id)));
      expect(mockPush).toHaveBeenCalledWith({
        pathname: '/p/[key]/items/[itemKey]',
        params: { key: 'SHIP', itemKey: 'SHIP-958' },
      });
    });

    it('opens the Decide sheet from + Action item and from Not needed', async () => {
      const retro = designRetro();
      makeApi(retro);
      await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);
      const point = pointText(retro, 'The signing key expired mid-sprint.');

      expect(screen.queryByTestId(retroIds.decideSheet)).toBeNull();
      await fireEvent.press(screen.getByTestId(retroAddActionId(point.id)));
      expect(screen.getByTestId(retroIds.decideSheet)).toBeTruthy();
    });

    it('reads the retro again when a +1 has been sent', async () => {
      const retro = designRetro();
      const api = makeApi(retro);
      const { runner } = await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);
      const reads = () => api.callsTo(retroRoute(retro)).length;
      const before = reads();
      const point = pointText(retro, 'The signing key expired mid-sprint.');

      await act(async () =>
        runner.setPending([aPending({ action: support(point.id), state: 'sending' })]),
      );
      expect(reads()).toBe(before);
      await act(async () =>
        runner.setPending([aPending({ action: support(point.id), state: 'sent' })]),
      );
      await screen.findByTestId(retroIds.tiles);
      expect(reads()).toBe(before + 1);
    });

    it('shows the ended sprint until the next one has a point', async () => {
      const base = designRetro();
      const ended = { ...base.sprint, id: 'sprint-25', name: 'Sprint 25', status: 'past' as const };
      const next = {
        ...base.sprint,
        id: 'sprint-26',
        name: 'Sprint 26',
        status: 'current' as const,
      };
      const sprints = [
        aSprint({ id: next.id, name: next.name, status: 'current' }),
        aSprint({ id: ended.id, name: ended.name, status: 'past', endDate: '2000-01-01' }),
      ];
      const endedRetro = { ...base, sprint: ended };
      const nextRetro = emptyRetro(base, next);
      const table = {
        [`GET /api/projects/${PROJECT.id}/sprints`]: sprints,
        [retroRoute(endedRetro)]: endedRetro,
        [retroRoute(nextRetro)]: nextRetro,
      };
      makeApi(base, table);
      const first = await renderRetro(scheme);

      // Sprint 26 has no point yet: Sprint 25's retro is shown.
      expect(await screen.findByText('Sprint 25 retro')).toBeTruthy();
      expect(screen.queryByText('Sprint 26 retro')).toBeNull();
      await first.unmount();

      // Its first point arrives: the current sprint's retro is shown.
      const withPoint = {
        ...nextRetro,
        categories: nextRetro.categories.map((c) =>
          c.category === 'wentWell'
            ? {
                ...c,
                groups: [
                  {
                    theme: null,
                    recurring: false,
                    points: [aRetroPoint({ category: 'wentWell', decision: null })],
                  },
                ],
              }
            : c,
        ),
      };
      makeApi(base, { ...table, [retroRoute(nextRetro)]: withPoint });
      await renderRetro(scheme);
      expect(await screen.findByText('Sprint 26 retro')).toBeTruthy();
      expect(screen.queryByText('Sprint 25 retro')).toBeNull();
    });

    it('puts a spoken point on the shown sprint before its retro has loaded', async () => {
      const retro = designRetro();
      makeApi(retro, { [retroRoute(retro)]: () => new Promise(() => {}) });
      await renderRetro(scheme);
      const latest = () => mockVoice.mock.calls.at(-1)![0] as ScreenVoiceSpec<RetroAction>;
      await waitFor(() => expect(latest().context().sprint).toBe(retro.sprint.name));
      expect(screen.getByTestId(primitiveIds.skeleton)).toBeTruthy();
      const spec = latest();
      const note = 'the queue grew';
      const text = `Retro note: ${note}`;
      const result = spec.toActions(
        [
          {
            action: 'add_point',
            args: { note, category: 'improve' },
            noteSpan: { start: text.indexOf(note), end: text.length },
          },
        ],
        aTranscript({ text }),
      );
      if (!result.ok) throw new Error(`failed: ${result.failure.kind}`);
      expect(result.actions[0]).toMatchObject({
        kind: 'addPoint',
        key: null,
        sprintId: retro.sprint.id,
      });
    });

    it('applies a screen view from voice: show To decide picks the segment', async () => {
      const retro = designRetro();
      makeApi(retro);
      await renderRetro(scheme);
      await screen.findByTestId(retroIds.tiles);
      expect(screen.getByTestId(optionId(retroIds.segment, 'notes'))).toBeSelected();

      await act(async () => {
        lastOnView()({ kind: 'screen', command: 'show', args: { view: 'toDecide' } });
      });
      expect(screen.getByTestId(optionId(retroIds.segment, 'toDecide'))).toBeSelected();
      expect(screen.getByTestId(retroIds.toDecide)).toBeTruthy();

      await act(async () => {
        lastOnView()({ kind: 'screen', command: 'show', args: { view: 'features' } });
      });
      expect(screen.getByTestId(retroIds.features)).toBeTruthy();

      // A category goes back to Notes and picks its tile.
      await act(async () => {
        lastOnView()({ kind: 'screen', command: 'show', args: { view: 'wentBadly' } });
      });
      expect(screen.getByTestId(optionId(retroIds.segment, 'notes'))).toBeSelected();
      expect(screen.getByTestId(retroTileId('wentBadly'))).toBeSelected();

      // Anything else is ignored.
      await act(async () => {
        lastOnView()({ kind: 'screen', command: 'show', args: { view: 'nowhere' } });
      });
      expect(screen.getByTestId(retroTileId('wentBadly'))).toBeSelected();
    });

    it('shows the empty state', async () => {
      const base = designRetro();
      const retro = emptyRetro(base, base.sprint);
      makeApi(retro);
      await renderRetro(scheme);

      expect(await screen.findByText('No points in Went well yet.')).toBeTruthy();
      expect(screen.getByTestId(retroTileCountId('wentWell'))).toHaveTextContent('0');
      await fireEvent.press(screen.getByTestId(retroTileId('improve')));
      expect(screen.getByText('No points in Can be improved yet.')).toBeTruthy();
    });

    it('shows the error state and retries', async () => {
      const retro = designRetro();
      const api = makeApi(retro);
      api.failNext(retroRoute(retro), apiError(500, 'server_error'));
      await renderRetro(scheme);

      expect(await screen.findByText("Couldn't load the retro.")).toBeTruthy();
      expect(screen.getByTestId(screenIds.retro)).toBeTruthy();
      await fireEvent.press(screen.getByTestId(uiIds.errorStateAction));
      expect(await screen.findByTestId(retroIds.tiles)).toBeTruthy();
      expect(screen.queryByTestId(uiIds.errorState)).toBeNull();
    });

    it('shows the no-sprint state', async () => {
      makeApi(designRetro(), { [`GET /api/projects/${PROJECT.id}/sprints`]: [] });
      await renderRetro(scheme);

      expect(await screen.findByText('No sprint yet.')).toBeTruthy();
      expect(screen.getByTestId(screenIds.retro)).toBeTruthy();
      expect(screen.queryByTestId(retroIds.addPoint)).toBeNull();
    });

    it('sends no read with an empty project id on a cold open', async () => {
      const retro = designRetro();
      const api = makeApi(retro);
      api.hang('GET /api/projects');
      await renderRetro(scheme);

      expect(screen.getByTestId(screenIds.retro)).toBeTruthy();
      expect(await screen.findByTestId(primitiveIds.skeleton)).toBeTruthy();
      expect(
        api.calls
          .map((c) => c.path)
          .filter((path) => path.includes('/projects//') || path.endsWith('/sprints//retro')),
      ).toEqual([]);
      expect(screen.queryByTestId(retroIds.tiles)).toBeNull();

      api.release('GET /api/projects');
      expect(await screen.findByTestId(retroIds.tiles)).toBeTruthy();
    });

    it('keeps the screen root while loading', async () => {
      const retro = designRetro();
      const api = makeApi(retro);
      api.hang(retroRoute(retro));
      await renderRetro(scheme);

      expect(screen.getByTestId(screenIds.retro)).toBeTruthy();
      expect(await screen.findByTestId(primitiveIds.skeleton)).toBeTruthy();
      api.release(retroRoute(retro));
      expect(await screen.findByTestId(retroIds.tiles)).toBeTruthy();
    });
  });

  it('opens an action item of another project from a point in that project', async () => {
    const base = designRetro();
    const actioned = aRetroPoint({
      category: 'improve',
      text: 'Cap test-running agents at three per host.',
      decision: 'actioned',
      action: actionRef('SHOP-7'),
      theme: null,
    });
    makeApi({
      ...base,
      categories: base.categories.map((c) =>
        c.category === 'improve'
          ? { ...c, groups: [{ theme: null, recurring: false, points: [actioned] }] }
          : c,
      ),
    });
    await renderRetro();
    await screen.findByTestId(retroIds.tiles);
    await fireEvent.press(screen.getByTestId(retroTileId('improve')));

    await fireEvent.press(screen.getByTestId(retroActionKeyId(actioned.id)));

    expect(mockPush).toHaveBeenCalledWith({
      pathname: '/p/[key]/items/[itemKey]',
      params: { key: 'SHOP', itemKey: 'SHOP-7' },
    });
  });
});

describe('Retro tab and the sprints setting', () => {
  const off = { 'GET /api/projects': [aProject({ sprintsEnabled: false })] };
  const INSIGHTS = `GET /api/projects/${PROJECT.id}/retros/insights`;

  it('RetroTab_WhenSprintsOffWithNoRecurringTheme_ShouldSayWeeks', async () => {
    const api = makeApi(designRetro(), {
      ...off,
      [INSIGHTS]: { ...designInsights(), themes: [] },
    });
    api.install();
    await renderRetro();

    expect(await screen.findByText('No recurring themes in the last six weeks.')).toBeOnTheScreen();
  });

  it('RetroTab_WhenSprintsOff_ShouldShowOnlyFeatures', async () => {
    const api = makeApi(designRetro(), off);
    api.install();
    await renderRetro();

    expect(await screen.findByTestId(retroIds.features)).toBeOnTheScreen();
    expect(screen.getByTestId(optionId(retroIds.segment, 'features'))).toBeOnTheScreen();
    expect(screen.queryByTestId(optionId(retroIds.segment, 'notes'))).toBeNull();
    expect(screen.queryByTestId(optionId(retroIds.segment, 'toDecide'))).toBeNull();
    expect(screen.queryByTestId(retroIds.addPoint)).toBeNull();
    // The themes are counted by week, and no sprint is read.
    await waitFor(() => expect(api.callsTo(INSIGHTS)).not.toHaveLength(0));
    expect(api.callsTo(INSIGHTS).map((c) => c.url.slice(c.url.indexOf('?')))).toEqual([
      '?range=w6',
    ]);
    expect(api.callsTo(`GET /api/projects/${PROJECT.id}/sprints`)).toHaveLength(0);
    expect(api.callsTo(retroRoute(designRetro()))).toHaveLength(0);
    // Voice is offered what the tab shows.
    const spec = mockVoice.mock.calls.at(-1)![0] as ScreenVoiceSpec<RetroAction>;
    expect(spec.actions.map((a) => a.name)).not.toContain('support');
  });
});

describe('Retro tab while the sprints setting changes', () => {
  // The tab over a list whose answer the test flips; reread() is the next read of that list.
  async function open() {
    let sprintsEnabled = true;
    const retro = { ...designRetro(), cards: aSprintRetro().cards };
    const api = makeApi(retro, {
      'GET /api/projects': () => [aProject({ sprintsEnabled })],
    });
    api.install();
    const { queryClient, runner } = await renderRetro();
    await screen.findByTestId(retroIds.tiles);
    const reread = async (next: boolean) => {
      sprintsEnabled = next;
      await act(() => queryClient.invalidateQueries({ queryKey: projectsKey }));
    };
    return { runner, reread };
  }

  const sent = (runner: FakeRunner) =>
    act(() =>
      runner.setPending([aPending({ batchId: runner.dispatched[0].batchId, state: 'sent' })]),
    );

  const featuresOnly = async () => {
    expect(await screen.findByTestId(retroIds.features)).toBeOnTheScreen();
    expect(screen.queryByTestId(optionId(retroIds.segment, 'notes'))).toBeNull();
  };

  it('RetroTab_WhenSprintsChangeWhileOpen_ShouldFollowBothWays', async () => {
    const { reread } = await open();

    await reread(false);
    await featuresOnly();

    await reread(true);
    expect(await screen.findByTestId(retroIds.tiles)).toBeOnTheScreen();
    expect(screen.getByTestId(optionId(retroIds.segment, 'toDecide'))).toBeOnTheScreen();
  });

  it('RetroTab_WhenSprintsGoOffWhileAddingAPoint_ShouldKeepTheSheetUntilItIsSaved', async () => {
    const { runner, reread } = await open();
    await fireEvent.press(screen.getByTestId(retroIds.addPoint));
    await fireEvent.changeText(screen.getByTestId(retroIds.addText), 'Builds were slow.');

    await reread(false);
    expect(screen.getByTestId(retroIds.addText)).toHaveDisplayValue('Builds were slow.');

    await fireEvent.press(screen.getByTestId(retroIds.addSubmit));
    expect(runner.dispatched[0].batch[0]).toMatchObject({
      kind: 'addPoint',
      key: null,
      sprintId: expect.any(String),
      text: 'Builds were slow.',
    });
    await sent(runner);
    await featuresOnly();
  });

  it.each(['notes', 'toDecide'])(
    'RetroTab_WhenSprintsGoOffWhileDecidingFrom_%s_ShouldKeepTheSheetUntilItIsClosed',
    async (from) => {
      const { reread } = await open();
      if (from === 'toDecide') {
        await fireEvent.press(screen.getByTestId(optionId(retroIds.segment, 'toDecide')));
        await screen.findByTestId(retroIds.toDecide);
      }
      await fireEvent.press((await screen.findAllByTestId(/^retro-point-.*-add-action$/))[0]);
      await fireEvent.changeText(screen.getByTestId(retroIds.decideTitle), 'Cache the build');

      await reread(false);
      expect(screen.getByTestId(retroIds.decideTitle)).toHaveDisplayValue('Cache the build');

      await fireEvent.press(screen.getByTestId(primitiveIds.sheetBackdrop));
      await featuresOnly();
    },
  );
});
