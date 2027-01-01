import { expect, test } from 'vitest';
import {
  crumbTrail,
  instanceSettingsTabs,
  isInstanceLevel,
  matchRoute,
  newItemPath,
  oldPromptsSettingsPattern,
  projectSettingsTabs,
  routeIds,
  routePath,
  type RouteId,
  type RouteParams,
  type RouteQuery,
} from './routes';

const project = { key: 'SHIP' };
const sprint = { key: 'SHIP', sprintId: 's 24' };

const samples: {
  [I in RouteId]: { params: RouteParams[I]; query?: RouteQuery; path: string; crumbs: string[] };
} = {
  login: {
    params: {},
    query: { returnUrl: '/p/SHIP/sprints?x=1' },
    path: '/login?returnUrl=%2Fp%2FSHIP%2Fsprints%3Fx%3D1',
    crumbs: ['ShipLean', 'Sign in'],
  },
  newProject: { params: {}, path: '/projects/new', crumbs: ['ShipLean', 'New project'] },
  instanceSettings: {
    params: { tab: 'users' },
    path: '/instance/users',
    crumbs: ['ShipLean', 'Instance settings'],
  },
  profile: { params: {}, path: '/profile', crumbs: ['ShipLean', 'Your profile'] },
  importStart: { params: {}, path: '/import', crumbs: ['ShipLean', 'Jira import'] },
  authorize: {
    params: {},
    query: { request: 'r-1' },
    path: '/authorize?request=r-1',
    crumbs: ['ShipLean', 'Connect an agent'],
  },
  mobileSignIn: {
    params: {},
    query: { challenge: 'c', state: 's', device: 'Pixel' },
    path: '/mobile/sign-in?challenge=c&state=s&device=Pixel',
    crumbs: ['ShipLean', 'Sign in to the app'],
  },
  storiesBacklog: {
    params: project,
    query: { mode: 'planning' },
    path: '/p/SHIP/backlogs/stories?mode=planning',
    crumbs: ['SHIP', 'Backlogs', 'Stories', 'Planning'],
  },
  featuresBacklog: {
    params: project,
    query: { mode: 'tree' },
    path: '/p/SHIP/backlogs/features?mode=tree',
    crumbs: ['SHIP', 'Backlogs', 'Features'],
  },
  epicsBacklog: {
    params: project,
    path: '/p/SHIP/backlogs/epics',
    crumbs: ['SHIP', 'Backlogs', 'Epics'],
  },
  workItem: {
    params: { ...project, itemKey: 'SHIP-141' },
    path: '/p/SHIP/items/SHIP-141',
    crumbs: ['SHIP', 'Backlogs', 'SHIP-141'],
  },
  workItemAttachment: {
    params: { ...project, itemKey: 'SHIP-101', attachmentId: 'a 1' },
    path: '/p/SHIP/items/SHIP-101/attachments/a%201',
    crumbs: ['SHIP', 'Backlogs', 'SHIP-101', 'Attachment'],
  },
  agentRun: {
    params: { ...project, itemKey: 'SHIP-101', runId: 'sess-1' },
    query: { turn: '1', errorsOnly: 'true' },
    path: '/p/SHIP/items/SHIP-101/runs/sess-1?turn=1&errorsOnly=true',
    crumbs: ['SHIP', 'Backlogs', 'SHIP-101', 'Agent run'],
  },
  taskChanges: {
    params: { ...project, itemKey: 'SHIP-142' },
    query: { commit: 'c-1', file: 'src/a b.ts', layout: 'split' },
    path: '/p/SHIP/items/SHIP-142/changes?commit=c-1&file=src%2Fa+b.ts&layout=split',
    crumbs: ['SHIP', 'Backlogs', 'SHIP-142', 'Changes'],
  },
  featureBoard: {
    params: { key: 'SHIP', itemKey: 'SHIP-101' },
    query: { settings: 'fields' },
    path: '/p/SHIP/items/SHIP-101/board?settings=fields',
    crumbs: ['SHIP', 'Backlogs', 'SHIP-101', 'Feature board', 'Settings'],
  },
  featureDemo: {
    params: { key: 'SHIP', itemKey: 'SHIP-99' },
    path: '/p/SHIP/items/SHIP-99/demo',
    crumbs: ['SHIP', 'Backlogs', 'SHIP-99', 'Demo'],
  },
  taskBoards: { params: project, path: '/p/SHIP/task-boards', crumbs: ['SHIP', 'Task boards'] },
  noFeatureBoard: {
    params: project,
    query: { settings: 'fields' },
    path: '/p/SHIP/task-boards/none?settings=fields',
    crumbs: ['SHIP', 'Task boards', 'No Feature', 'Settings'],
  },
  featureTimeline: {
    params: { key: 'SHIP', itemKey: 'SHIP-99' },
    query: {
      group: 'people',
      zoom: 'days',
      deps: 'off',
      cp: 'off',
      select: 'SHIP-192',
      view: 'json',
      from: 'feature',
    },
    path: '/p/SHIP/items/SHIP-99/timeline?group=people&zoom=days&deps=off&cp=off&select=SHIP-192&view=json&from=feature',
    crumbs: ['SHIP', 'Backlogs', 'SHIP-99', 'Timeline'],
  },
  storiesBoard: {
    params: project,
    query: { settings: 'columns' },
    path: '/p/SHIP/boards/stories?settings=columns',
    crumbs: ['SHIP', 'Boards', 'Stories', 'Settings'],
  },
  featuresBoard: {
    params: project,
    path: '/p/SHIP/boards/features',
    crumbs: ['SHIP', 'Boards', 'Features'],
  },
  epicsBoard: {
    params: project,
    path: '/p/SHIP/boards/epics',
    crumbs: ['SHIP', 'Boards', 'Epics'],
  },
  sprints: { params: project, path: '/p/SHIP/sprints', crumbs: ['SHIP', 'Sprints', 'All sprints'] },
  sprintBacklog: {
    params: sprint,
    path: '/p/SHIP/sprints/s%2024/backlog',
    crumbs: ['SHIP', 'Sprints', 'Sprint', 'Backlog'],
  },
  taskboard: {
    params: sprint,
    query: { settings: 'fields' },
    path: '/p/SHIP/sprints/s%2024/taskboard?settings=fields',
    crumbs: ['SHIP', 'Sprints', 'Sprint', 'Taskboard', 'Settings'],
  },
  capacity: {
    params: sprint,
    path: '/p/SHIP/sprints/s%2024/capacity',
    crumbs: ['SHIP', 'Sprints', 'Sprint', 'Capacity'],
  },
  sprintRetro: {
    params: sprint,
    path: '/p/SHIP/sprints/s%2024/retro',
    crumbs: ['SHIP', 'Sprints', 'Sprint', 'Retro'],
  },
  sprintDemo: {
    params: sprint,
    path: '/p/SHIP/sprints/s%2024/demo',
    crumbs: ['SHIP', 'Sprints', 'Sprint', 'Demo'],
  },
  retroFeatures: {
    params: project,
    path: '/p/SHIP/retros/features',
    crumbs: ['SHIP', 'Retrospectives', 'Features'],
  },
  retroItem: {
    params: { ...project, itemKey: 'SHIP-141' },
    query: { retro: 'r1', decide: 'open', point: 'p1' },
    path: '/p/SHIP/retros/items/SHIP-141?retro=r1&decide=open&point=p1',
    crumbs: ['SHIP', 'Retrospectives', 'Features', 'SHIP-141'],
  },
  retros: {
    params: project,
    query: {
      q: 'flaky',
      sprint: 's24',
      category: 'improve',
      recurring: 'true',
      selected: 'r1',
      noSprint: 'true',
      decision: 'undecided',
      unthemed: 'true',
    },
    path: '/p/SHIP/retros?q=flaky&sprint=s24&category=improve&recurring=true&selected=r1&noSprint=true&decision=undecided&unthemed=true',
    crumbs: ['SHIP', 'Retrospectives', 'Search'],
  },
  retroInsights: {
    params: project,
    query: { view: 'impact', range: 'w6' },
    path: '/p/SHIP/retros/insights?view=impact&range=w6',
    crumbs: ['SHIP', 'Retrospectives', 'Insights'],
  },
  meetings: {
    params: project,
    query: { from: '2026-10-01T00:00:00+00:00', unlinked: 'true', words: 'vendor' },
    path: '/p/SHIP/meetings?from=2026-10-01T00%3A00%3A00%2B00%3A00&unlinked=true&words=vendor',
    crumbs: ['SHIP', 'Meetings'],
  },
  meeting: {
    params: { ...project, meetingKey: 'SHIP-2400' },
    query: {},
    path: '/p/SHIP/meetings/SHIP-2400',
    crumbs: ['SHIP', 'Meetings', 'SHIP-2400'],
  },
  rituals: { params: project, path: '/p/SHIP/rituals', crumbs: ['SHIP', 'Rituals'] },
  ritualNew: {
    params: project,
    query: { starter: 'backlogTidy' },
    path: '/p/SHIP/rituals/new?starter=backlogTidy',
    crumbs: ['SHIP', 'Rituals', 'New ritual'],
  },
  ritual: {
    params: { ...project, ritualId: 'r 1' },
    query: { run: 'run-9' },
    path: '/p/SHIP/rituals/r%201?run=run-9',
    crumbs: ['SHIP', 'Rituals', 'Ritual'],
  },
  ritualEdit: {
    params: { ...project, ritualId: 'r-1' },
    path: '/p/SHIP/rituals/r-1/edit',
    crumbs: ['SHIP', 'Rituals', 'Ritual', 'Edit'],
  },
  designOverview: {
    params: project,
    query: { tier: 'DS3' },
    path: '/p/SHIP/design?tier=DS3',
    crumbs: ['SHIP', 'Design', 'Overview'],
  },
  designTokens: {
    params: project,
    query: {},
    path: '/p/SHIP/design/tokens',
    crumbs: ['SHIP', 'Design', 'Tokens'],
  },
  designMockups: {
    params: project,
    query: { label: 'shipped' },
    path: '/p/SHIP/design/mockups?label=shipped',
    crumbs: ['SHIP', 'Design', 'Mock-ups'],
  },
  designMockup: {
    params: { ...project, itemKey: 'SHIP-104' },
    query: { file: 'dashboard.html', view: 'pictures' },
    path: '/p/SHIP/design/mockups/SHIP-104?file=dashboard.html&view=pictures',
    crumbs: ['SHIP', 'Design', 'Mock-ups', 'SHIP-104'],
  },
  inspectionMetrics: {
    params: project,
    query: {
      view: 'period',
      range: 'quarter',
      cut: 'who',
      p: 's-23',
      select: 'SHIP-194',
      tab: 'features',
    },
    path: '/p/SHIP/inspection?view=period&range=quarter&cut=who&p=s-23&select=SHIP-194&tab=features',
    crumbs: ['SHIP', 'Inspection', 'Lead time'],
  },
  findings: {
    params: project,
    query: { installation: 'a.example' },
    path: '/p/SHIP/findings?installation=a.example',
    crumbs: ['SHIP', 'Findings'],
  },
  waysOfWorking: {
    params: project,
    query: { prompt: 'planReviewer' },
    path: '/p/SHIP/ways-of-working?prompt=planReviewer',
    crumbs: ['SHIP', 'Ways of working'],
  },
  jiraImport: { params: project, path: '/p/SHIP/import', crumbs: ['SHIP', 'Jira import'] },
  projectSettings: {
    params: { ...project, tab: 'states' },
    path: '/p/SHIP/settings/states',
    crumbs: ['SHIP', 'Settings', 'States'],
  },
  projectSettingsIndex: {
    params: project,
    path: '/p/SHIP/settings',
    crumbs: ['SHIP', 'Settings'],
  },
};

test('routes_ShouldBuildEveryPathAndCrumb', () => {
  expect(Object.keys(samples).sort()).toEqual([...routeIds].sort());

  for (const id of routeIds) {
    const sample = samples[id];
    const path = routePath(id, sample.params as never, sample.query);
    expect(path, id).toBe(sample.path);

    const [pathname, search = ''] = path.split('?');
    expect(matchRoute(pathname, search ? `?${search}` : ''), id).toEqual({
      id,
      params: sample.params,
      query: sample.query ?? {},
    });
    expect(crumbTrail(id, sample.params as never, sample.query), id).toEqual(sample.crumbs);
  }
});

test('routes_WhenNothingMatches_ShouldReturnUndefined', () => {
  expect(matchRoute('/')).toBeUndefined();
  expect(matchRoute('/p/SHIP')).toBeUndefined();
  expect(matchRoute('/instance/nope')).toBeUndefined();
  expect(matchRoute('/p/SHIP/settings/nope')).toBeUndefined();
});

test('routes_WhenQueryIsUnknown_ShouldDropIt', () => {
  expect(matchRoute('/p/SHIP/backlogs/stories', '?mode=bogus&x=1')?.query).toEqual({});
  expect(matchRoute('/p/SHIP/backlogs/stories/', '?mode=tree')?.query).toEqual({ mode: 'tree' });
});

test('routes_ShouldFlagInstanceLevelPages', () => {
  expect(routeIds.filter(isInstanceLevel).sort()).toEqual([
    'authorize',
    'importStart',
    'instanceSettings',
    'login',
    'mobileSignIn',
    'newProject',
    'profile',
  ]);
});

test('routes_WhenModeAndSettingsAreAbsent_ShouldDropTheExtraCrumb', () => {
  expect(crumbTrail('storiesBacklog', project)).toEqual(['SHIP', 'Backlogs', 'Stories']);
  expect(crumbTrail('storiesBacklog', project, { mode: 'tree' })).toEqual([
    'SHIP',
    'Backlogs',
    'Stories',
  ]);
  expect(crumbTrail('epicsBoard', project)).toEqual(['SHIP', 'Boards', 'Epics']);
});

test('routes_WhenSettingsTabIsDemos_ShouldMatchItAfterIntegrations', () => {
  expect(matchRoute('/p/SHIP/settings/demos')?.id).toBe('projectSettings');
  expect(projectSettingsTabs.indexOf('integrations')).toBeGreaterThanOrEqual(0);
  expect(projectSettingsTabs.indexOf('integrations')).toBeLessThan(
    projectSettingsTabs.indexOf('demos'),
  );
});

// SHIP-2280: Prompts left Project settings; Inspection comes after Demos.
test('routes_WhenSettingsTabIsInspection_ShouldMatchItAfterDemos', () => {
  expect(matchRoute('/p/SHIP/settings/inspection')?.id).toBe('projectSettings');
  expect(projectSettingsTabs.indexOf('demos')).toBeGreaterThanOrEqual(0);
  expect(projectSettingsTabs.indexOf('demos')).toBeLessThan(
    projectSettingsTabs.indexOf('inspection'),
  );
});

// The old Prompts tab is no settings tab any more: the route table only redirects its address (D9).
test('routes_WhenOldPromptsSettingsAddress_ShouldMatchNoScreen', () => {
  expect(projectSettingsTabs).not.toContain('prompts');
  expect(matchRoute('/p/SHIP/settings/prompts', '?prompt=guide')).toBeUndefined();
  expect(oldPromptsSettingsPattern).toBe('/p/:key/settings/prompts');
});

test('Routes_WhenWaysOfWorking_ShouldBuildThePathWithPrompt', () => {
  expect(routePath('waysOfWorking', { key: 'SHIP' }, { prompt: 'planReviewer' })).toBe(
    '/p/SHIP/ways-of-working?prompt=planReviewer',
  );
  expect(routePath('waysOfWorking', { key: 'SHIP' })).toBe('/p/SHIP/ways-of-working');
  const matched = matchRoute('/p/SHIP/ways-of-working', '?prompt=guide&item=SHIP-7');
  expect(matched).toEqual({
    id: 'waysOfWorking',
    params: { key: 'SHIP' },
    query: { prompt: 'guide', item: 'SHIP-7' },
  });
  expect(crumbTrail('waysOfWorking', { key: 'SHIP' })).toEqual(['SHIP', 'Ways of working']);
});

test('routes_WhenAgentRunAddress_ShouldMatchWithItsParamsAndQuery', () => {
  const path = routePath(
    'agentRun',
    { key: 'SHIP', itemKey: 'SHIP-171', runId: 'sess 1' },
    { turn: '2', errorsOnly: 'true', row: 'r1', q: 'test' },
  );
  expect(path).toBe('/p/SHIP/items/SHIP-171/runs/sess%201?turn=2&errorsOnly=true&row=r1&q=test');
  const [pathname, search] = path.split('?');
  expect(matchRoute(pathname, search)).toEqual({
    id: 'agentRun',
    params: { key: 'SHIP', itemKey: 'SHIP-171', runId: 'sess 1' },
    query: { turn: '2', errorsOnly: 'true', row: 'r1', q: 'test' },
  });
  expect(crumbTrail('agentRun', { key: 'SHIP', itemKey: 'SHIP-171', runId: 'a' })).toEqual([
    'SHIP',
    'Backlogs',
    'SHIP-171',
    'Agent run',
  ]);
  expect(isInstanceLevel('agentRun')).toBe(false);
});

test('routes_WhenInstanceTabIsAgents_ShouldMatchIt', () => {
  expect(matchRoute('/instance/agents')?.id).toBe('instanceSettings');
});

test('routes_WhenTheAgentsTabHasARunsFilter_ShouldRoundTripIt', () => {
  const query = { words: 'timeout', connection: 'c-1', kind: 'demo', state: 'failed', run: 'r-1' };
  const path = routePath('instanceSettings', { tab: 'agents' }, query);
  expect(path).toBe('/instance/agents?words=timeout&connection=c-1&kind=demo&state=failed&run=r-1');
  const [pathname, search] = path.split('?');
  expect(matchRoute(pathname, `?${search}`)?.query).toEqual(query);
});

test('routes_WhenInstanceTabIsBackups_ShouldMatchItAfterAgents', () => {
  expect(matchRoute('/instance/backups')?.id).toBe('instanceSettings');
  expect(routePath('instanceSettings', { tab: 'backups' })).toBe('/instance/backups');
  expect(instanceSettingsTabs.indexOf('agents')).toBeGreaterThanOrEqual(0);
  expect(instanceSettingsTabs.indexOf('agents')).toBeLessThan(
    instanceSettingsTabs.indexOf('backups'),
  );
});

test('routes_WhenInstanceTabIsIntegrations_ShouldMatchIt', () => {
  expect(matchRoute('/instance/integrations')?.id).toBe('instanceSettings');
});

test('routes_WhenProjectRouteHasItem_ShouldRoundTripIt', () => {
  expect(routePath('storiesBoard', { key: 'SHIP' }, { item: 'SHIP-12' })).toBe(
    '/p/SHIP/boards/stories?item=SHIP-12',
  );
  expect(matchRoute('/p/SHIP/boards/stories', '?item=SHIP-12')?.query).toEqual({ item: 'SHIP-12' });
  expect(
    routePath('taskboard', { key: 'SHIP', sprintId: 's1' }, { settings: 'x', item: 'A-1' }),
  ).toBe('/p/SHIP/sprints/s1/taskboard?settings=x&item=A-1');
  expect(matchRoute('/p/SHIP/sprints/s1/taskboard', '?item=A-1')?.query).toEqual({ item: 'A-1' });
});

test('routes_WhenInstallRouteHasItem_ShouldDropIt', () => {
  expect(routePath('login', {}, { item: 'SHIP-12' })).toBe('/login');
  expect(matchRoute('/login', '?item=SHIP-12')?.query).toEqual({});
});

test('routes_WhenItemIsEmpty_ShouldDropIt', () => {
  expect(matchRoute('/p/SHIP/boards/stories', '?item=')?.query).toEqual({});
  expect(routePath('storiesBoard', { key: 'SHIP' }, { item: '' })).toBe('/p/SHIP/boards/stories');
});

test('newItemPath_WhenEachKind_ShouldBuildTheBacklogAddress', () => {
  expect(newItemPath('SHIP', 'epic')).toBe('/p/SHIP/backlogs/epics?new=epic');
  expect(newItemPath('SHIP', 'feature')).toBe('/p/SHIP/backlogs/features?new=feature');
  expect(newItemPath('SHIP', 'story')).toBe('/p/SHIP/backlogs/stories?new=story');
  expect(newItemPath('SHIP', 'bug')).toBe('/p/SHIP/backlogs/stories?new=bug');
  expect(newItemPath('A B', 'bug')).toBe('/p/A%20B/backlogs/stories?new=bug');
});

test('routes_WhenBacklogHasNew_ShouldStillMatchAndKeepIt', () => {
  for (const [path, kind] of [
    ['/p/SHIP/backlogs/stories', 'bug'],
    ['/p/SHIP/backlogs/features', 'feature'],
    ['/p/SHIP/backlogs/epics', 'epic'],
  ] as const) {
    const matched = matchRoute(path, `?new=${kind}&mode=tree`);
    expect(matched?.query, path).toEqual({ new: kind, mode: 'tree' });
  }
});

test('routes_WhenNewIsNotAKind_ShouldDropIt', () => {
  expect(matchRoute('/p/SHIP/backlogs/stories', '?new=task')?.query).toEqual({});
  expect(matchRoute('/p/SHIP/boards/stories', '?new=story')?.query).toEqual({});
});

test('routes_WhenWorkItemHasAddLink_ShouldKeepOnlyAKnownType', () => {
  expect(matchRoute('/p/SHIP/items/SHIP-141', '?addLink=causedBy')?.query).toEqual({
    addLink: 'causedBy',
  });
  expect(matchRoute('/p/SHIP/items/SHIP-141', '?addLink=related')?.query).toEqual({});
});

test('routes_SprintRetro_ShouldKeepDecidePointViewAndWrittenBy', () => {
  const query = { decide: 'open', point: 'p1', view: 'item', writtenBy: 'agents' };
  const path = routePath('sprintRetro', sprint, query);
  expect(path).toBe('/p/SHIP/sprints/s%2024/retro?decide=open&point=p1&view=item&writtenBy=agents');
  const [pathname, search] = path.split('?');
  expect(matchRoute(pathname, `?${search}`)?.query).toEqual(query);
});

test('routes_WhenInspectionHasNoView_ShouldCrumbOverview', () => {
  expect(crumbTrail('inspectionMetrics', project)).toEqual(['SHIP', 'Inspection', 'Overview']);
  expect(matchRoute('/p/SHIP/inspection')?.id).toBe('inspectionMetrics');
});

// SHIP-2676 C8: Rituals is the last settings tab, and its four routes match (new before the ritual's id).
test('routes_WhenSettingsTabIsRituals_ShouldMatchItAfterInspection', () => {
  expect(matchRoute('/p/SHIP/settings/rituals')?.id).toBe('projectSettings');
  expect(projectSettingsTabs[projectSettingsTabs.length - 1]).toBe('rituals');
  expect(projectSettingsTabs.indexOf('inspection')).toBe(projectSettingsTabs.length - 2);
  expect(crumbTrail('projectSettings', { key: 'SHIP', tab: 'rituals' })).toEqual([
    'SHIP',
    'Settings',
    'Rituals',
  ]);
});

test('routes_WhenRitualsAddresses_ShouldMatchEachRoute', () => {
  expect(matchRoute('/p/SHIP/rituals')?.id).toBe('rituals');
  expect(matchRoute('/p/SHIP/rituals/new', '?starter=backlogTidy')).toMatchObject({
    id: 'ritualNew',
    query: { starter: 'backlogTidy' },
  });
  expect(matchRoute('/p/SHIP/rituals/r-1', '?run=run-9')).toMatchObject({
    id: 'ritual',
    params: { key: 'SHIP', ritualId: 'r-1' },
    query: { run: 'run-9' },
  });
  expect(matchRoute('/p/SHIP/rituals/r-1/edit')).toMatchObject({
    id: 'ritualEdit',
    params: { ritualId: 'r-1' },
  });
});

test('routes_WhenRitualsRoutesBuilt_ShouldGiveTheAddressesAndCrumbs', () => {
  expect(routePath('rituals', { key: 'SHIP' })).toBe('/p/SHIP/rituals');
  expect(routePath('ritualNew', { key: 'SHIP' }, { starter: 'dependencyCheck' })).toBe(
    '/p/SHIP/rituals/new?starter=dependencyCheck',
  );
  expect(routePath('ritual', { key: 'SHIP', ritualId: 'r-1' }, { run: 'run-9' })).toBe(
    '/p/SHIP/rituals/r-1?run=run-9',
  );
  expect(routePath('ritualEdit', { key: 'SHIP', ritualId: 'r-1' })).toBe(
    '/p/SHIP/rituals/r-1/edit',
  );
  expect(crumbTrail('rituals', { key: 'SHIP' })).toEqual(['SHIP', 'Rituals']);
  expect(crumbTrail('ritualNew', { key: 'SHIP' })).toEqual(['SHIP', 'Rituals', 'New ritual']);
  expect(crumbTrail('ritual', { key: 'SHIP', ritualId: 'r-1' })).toEqual([
    'SHIP',
    'Rituals',
    'Ritual',
  ]);
  expect(crumbTrail('ritualEdit', { key: 'SHIP', ritualId: 'r-1' })).toEqual([
    'SHIP',
    'Rituals',
    'Ritual',
    'Edit',
  ]);
});
