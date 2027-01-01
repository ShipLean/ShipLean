import { isValidElement, type ReactElement } from 'react';
import { expect, test, vi } from 'vitest';
import { InstanceGeneralSlot } from '../slots/InstanceGeneralSlot';
import { SettingsDemosSlot } from '../slots/SettingsDemosSlot';
import { SettingsIntegrationsSlot } from '../slots/SettingsIntegrationsSlot';
import { SettingsStatesSlot } from '../slots/SettingsStatesSlot';
import { AgentRunsSlot } from '../slots/AgentRunsSlot';
import { SettingsInspectionSlot } from '../slots/SettingsInspectionSlot';
import { DiscussionSlot } from '../slots/DiscussionSlot';
import { LinksSlot } from '../slots/LinksSlot';
import { SideSlot } from '../slots/SideSlot';
import { TasksSlot } from '../slots/TasksSlot';
import { WorkItemRetroSlot, type WorkItemRetroSlotProps } from '../slots/WorkItemRetroSlot';
import { backlogSlots } from './backlogSlots';
import { boardSlots } from './boardSlots';
import { capacitySlots } from './capacitySlots';
import { importSlots } from './importSlots';
import { inspectionMetricsSlots } from './inspectionMetricsSlots';
import { findingsViewProps } from './findingsViewProps';
import { instanceSettingsSlots } from './instanceSettingsSlots';
import { backlogRouteIds, boardRouteIds, pageRouteIds } from './pageRouteIds';
import { projectSettingsSlots } from './projectSettingsSlots';
import { retroFeaturesSlots } from './retroFeaturesSlots';
import { retroInsightsSlots } from './retroInsightsSlots';
import { meetingSlots } from './meetingSlots';
import { meetingsSlots } from './meetingsSlots';
import { retroItemSlots } from './retroItemSlots';
import { retrosSlots } from './retrosSlots';
import { sprintDemoSlots } from './sprintDemoSlots';
import { sprintRetroSlots } from './sprintRetroSlots';
import { sprintBacklogSlots } from './sprintBacklogSlots';
import { sprintsSlots } from './sprintsSlots';
import { taskboardSlots } from './taskboardSlots';
import { attachmentSlots, workItemSlots } from './workItemSlots';
import { projectDto, sprintDto } from './pagesFixtures';
import inspectionView from '../../../ShipLean.TestSupport/DtoFixtures/views/inspection-metrics-view.json' with { type: 'json' };
import type { InspectionMetricsViewDto } from '@shiplean/core/api/views';

const project = projectDto('SHIP');
const sprint = sprintDto('sprint-24');
const sprints = [sprint];

function element(node: unknown): ReactElement<Record<string, unknown>> {
  if (!isValidElement<Record<string, unknown>>(node)) throw new Error('expected an element');
  return node;
}

test('boardSlots_WhenSettingsInQuery_ShouldPassSectionAndTheProject', () => {
  const slots = boardSlots(project, 'features', new URLSearchParams('settings=columns'), vi.fn());
  expect(slots.board).toEqual({ project, level: 'features' });
  expect(slots.boardSettings).toMatchObject({ project, level: 'features', section: 'columns' });
});

test('boardSlots_WhenSettingsAbsent_ShouldPassNoSection', () => {
  const slots = boardSlots(project, 'stories', new URLSearchParams('other=1'), vi.fn());
  expect(slots.boardSettings.section).toBeUndefined();
});

test('boardSlots_WhenSectionChangedAndClosed_ShouldSetAndRemoveTheQueryKeepingTheRest', () => {
  const setParams = vi.fn();
  const slots = boardSlots(
    project,
    'stories',
    new URLSearchParams('settings=columns&x=1'),
    setParams,
  );

  slots.boardSettings.onSectionChange('swimlanes');
  const [changed, changedOptions] = setParams.mock.calls[0] as [URLSearchParams, unknown];
  expect(changed.toString()).toBe('settings=swimlanes&x=1');
  expect(changedOptions).toEqual({ replace: true });

  slots.boardSettings.onClose();
  const [closed, closedOptions] = setParams.mock.calls[1] as [URLSearchParams, unknown];
  expect(closed.toString()).toBe('x=1');
  expect(closedOptions).toBeUndefined();
});

test('taskboardSlots_WhenSettingsInQuery_ShouldPassSectionAndTheSprint', () => {
  const slots = taskboardSlots(
    project,
    sprint,
    sprints,
    new URLSearchParams('settings=fields'),
    vi.fn(),
  );
  expect(slots.taskboardSettings).toMatchObject({ project, sprint, sprints, section: 'fields' });
  expect(slots.taskboard).toEqual({ project, sprint, sprints });
  expect(slots.header).toEqual({ variant: 'slim', project, sprint, sprints, tab: 'taskboard' });
});

test('taskboardSlots_WhenClosed_ShouldRemoveTheSettingsQuery', () => {
  const setParams = vi.fn();
  const slots = taskboardSlots(
    project,
    sprint,
    sprints,
    new URLSearchParams('settings=fields&a=b'),
    setParams,
  );
  slots.taskboardSettings.onClose();
  const [closed] = setParams.mock.calls[0] as [URLSearchParams];
  expect(closed.toString()).toBe('a=b');
});

test('sprintPages_ShouldPassTheSprintAndTheRightHeader', () => {
  expect(sprintBacklogSlots(project, sprint, sprints)).toEqual({
    header: { variant: 'full', project, sprint, sprints, tab: 'backlog' },
    sprintBacklog: { project, sprint, sprints },
  });
  expect(capacitySlots(project, sprint, sprints)).toEqual({
    header: { variant: 'full', project, sprint, sprints, tab: 'capacity' },
    capacity: { project, sprint, sprints },
  });
  expect(sprintRetroSlots(project, sprint, sprints)).toEqual({
    sprintRetro: {
      project,
      sprint,
      header: { variant: 'full', project, sprint, sprints, tab: 'retro' },
    },
  });
  expect(sprintDemoSlots(project, sprint, sprints)).toEqual({
    header: { variant: 'full', project, sprint, sprints, tab: 'demo' },
    sprintDemo: { project, sprint, sprints },
  });
  expect(sprintsSlots(project, sprints)).toEqual({
    sprintsList: { project, sprints },
    newSprintRail: { project, sprints },
  });
});

test('retroPages_ShouldPassTheProjectToTheirOneSlot', () => {
  expect(retrosSlots(project)).toEqual({ retrosSearch: { project } });
  expect(retroInsightsSlots(project)).toEqual({ retroInsights: { project } });
  expect(retroFeaturesSlots(project)).toEqual({ retroFeatures: { project } });
  expect(retroItemSlots(project, 'SHIP-141')).toEqual({
    retroItem: { project, itemKey: 'SHIP-141' },
  });
});

test('backlogSlots_WhenStoriesInEachMode_ShouldMountOnlyThatModesSlot', () => {
  const props = (mode: 'list' | 'planning' | 'tree') => ({ project, level: 'stories', mode });
  const list = backlogSlots(project, 'stories', 'list');
  expect(list.listMode).toEqual(props('list'));
  expect([list.planningMode, list.treeMode, list.levelBacklog]).toEqual([
    undefined,
    undefined,
    undefined,
  ]);
  const planning = backlogSlots(project, 'stories', 'planning');
  expect(planning.planningMode).toEqual(props('planning'));
  expect([planning.listMode, planning.treeMode]).toEqual([undefined, undefined]);
  const tree = backlogSlots(project, 'stories', 'tree');
  expect(tree.treeMode).toEqual(props('tree'));
  expect([tree.listMode, tree.planningMode]).toEqual([undefined, undefined]);
});

test('backlogSlots_WhenFeaturesOrEpics_ShouldMountTheLevelBacklogOnly', () => {
  for (const level of ['features', 'epics'] as const) {
    const slots = backlogSlots(project, level, 'list');
    expect(slots.levelBacklog).toEqual({ project, level, mode: 'list' });
    expect([slots.listMode, slots.planningMode, slots.treeMode]).toEqual([
      undefined,
      undefined,
      undefined,
    ]);
  }
});

test('projectSettingsSlots_ShouldFrameEveryTabAndHandOverTheThreeContents', () => {
  for (const tab of [
    'general',
    'states',
    'members',
    'sprints',
    'integrations',
    'demos',
    'inspection',
    'rituals',
  ] as const) {
    const { settingsDraft } = projectSettingsSlots(project, tab);
    expect(settingsDraft).toMatchObject({ project, tab });
    const states = element(settingsDraft.states);
    expect(states.type).toBe(SettingsStatesSlot);
    expect(states.props).toEqual({ project, tab });
    const integrations = element(settingsDraft.integrations);
    expect(integrations.type).toBe(SettingsIntegrationsSlot);
    expect(integrations.props).toEqual({ project, tab });
    const demos = element(settingsDraft.demos);
    expect(demos.type).toBe(SettingsDemosSlot);
    expect(demos.props).toEqual({ project, tab });
    const inspection = element(settingsDraft.inspection);
    expect(inspection.type).toBe(SettingsInspectionSlot);
    expect(inspection.props).toEqual({ project, tab });
    // SHIP-2280: the prompts are their own page now, Ways of working.
    expect(settingsDraft).not.toHaveProperty('prompts');
  }
});

test('instanceSettingsSlots_ShouldMountTheSlotOfTheTabOnly', () => {
  expect(instanceSettingsSlots('general')).toEqual({
    instanceGeneral: { tab: 'general' },
    instanceUsers: undefined,
    instanceProjects: undefined,
    instanceIntegrations: undefined,
    instanceAnalytics: undefined,
    instanceAgents: undefined,
  });
  expect(instanceSettingsSlots('users')).toEqual({
    instanceGeneral: undefined,
    instanceUsers: { tab: 'users' },
    instanceProjects: undefined,
    instanceIntegrations: undefined,
    instanceAnalytics: undefined,
    instanceAgents: undefined,
  });
  expect(instanceSettingsSlots('projects')).toEqual({
    instanceGeneral: undefined,
    instanceUsers: undefined,
    instanceProjects: { tab: 'projects' },
    instanceIntegrations: undefined,
    instanceAnalytics: undefined,
    instanceAgents: undefined,
  });
  expect(instanceSettingsSlots('integrations')).toEqual({
    instanceGeneral: undefined,
    instanceUsers: undefined,
    instanceProjects: undefined,
    instanceIntegrations: { tab: 'integrations' },
    instanceAnalytics: undefined,
    instanceAgents: undefined,
  });
  expect(instanceSettingsSlots('analytics')).toEqual({
    instanceGeneral: undefined,
    instanceUsers: undefined,
    instanceProjects: undefined,
    instanceIntegrations: undefined,
    instanceAnalytics: { tab: 'analytics' },
    instanceAgents: undefined,
  });
  expect(instanceSettingsSlots('agents')).toEqual({
    instanceGeneral: undefined,
    instanceUsers: undefined,
    instanceProjects: undefined,
    instanceIntegrations: undefined,
    instanceAnalytics: undefined,
    instanceAgents: { tab: 'agents' },
  });
  expect(instanceSettingsSlots('inspection')).toEqual({
    instanceInspection: { tab: 'inspection' },
  });
  expect(instanceSettingsSlots('backups')).toEqual({ instanceBackups: { tab: 'backups' } });
  expect(InstanceGeneralSlot).toBeDefined();
});

test('workItemSlots_ShouldHandTheFormTheFourOtherSlots', () => {
  const { form } = workItemSlots(project, 'SHIP-141');
  expect(form).toMatchObject({ project, itemKey: 'SHIP-141' });
  const given = { links: LinksSlot, tasks: TasksSlot, discussion: DiscussionSlot, side: SideSlot };
  for (const [name, slot] of Object.entries(given)) {
    const node = element(form[name as keyof typeof given]);
    expect(node.type).toBe(slot);
    expect(node.props).toEqual({ project, itemKey: 'SHIP-141' });
  }
});

test('workItemSlots_ShouldFillTheAgentRunsNodeWithTheAgentRunsSlot', () => {
  const agentRuns = workItemSlots(project, 'SHIP-141').form.agentRuns as ReactElement;
  expect(agentRuns.type).toBe(AgentRunsSlot);
  expect(agentRuns.props).toEqual({ project, itemKey: 'SHIP-141' });
});

test('workItemSlots_ShouldFillTheRetroNodeWithTheRetroSlot', () => {
  const retro = workItemSlots(project, 'SHIP-141').form
    .retro as ReactElement<WorkItemRetroSlotProps>;
  expect(retro.type).toBe(WorkItemRetroSlot);
  expect(retro.props).toEqual({ project, itemKey: 'SHIP-141' });
});

test('attachmentSlots_ShouldPassTheProjectItemAndAttachment', () => {
  expect(attachmentSlots(project, 'SHIP-101', 'a1')).toEqual({
    attachment: { project, itemKey: 'SHIP-101', attachmentId: 'a1' },
  });
});

test('importSlots_ShouldPassTheProjectOrNull', () => {
  expect(importSlots(project)).toEqual({ importStepper: { project }, importRun: { project } });
  expect(importSlots(null)).toEqual({
    importStepper: { project: null },
    importRun: { project: null },
  });
});

test('pageRouteIds_ShouldNameTheScreenEachPageReports', () => {
  expect(backlogRouteIds).toEqual({
    stories: 'storiesBacklog',
    features: 'featuresBacklog',
    epics: 'epicsBacklog',
  });
  expect(boardRouteIds).toEqual({
    stories: 'storiesBoard',
    features: 'featuresBoard',
    epics: 'epicsBoard',
  });
  expect(pageRouteIds).toEqual({
    workItem: 'workItem',
    workItemAttachment: 'workItemAttachment',
    agentRun: 'agentRun',
    taskChanges: 'taskChanges',
    featureBoard: 'featureBoard',
    featureTimeline: 'featureTimeline',
    featureDemo: 'featureDemo',
    taskBoards: 'taskBoards',
    noFeatureBoard: 'noFeatureBoard',
    sprints: 'sprints',
    sprintBacklog: 'sprintBacklog',
    taskboard: 'taskboard',
    capacity: 'capacity',
    sprintRetro: 'sprintRetro',
    sprintDemo: 'sprintDemo',
    retros: 'retros',
    retroFeatures: 'retroFeatures',
    retroItem: 'retroItem',
    retroInsights: 'retroInsights',
    meetings: 'meetings',
    meeting: 'meeting',
    rituals: 'rituals',
    ritualNew: 'ritualNew',
    ritual: 'ritual',
    ritualEdit: 'ritualEdit',
    designOverview: 'designOverview',
    designTokens: 'designTokens',
    designMockups: 'designMockups',
    designMockup: 'designMockup',
    inspectionMetrics: 'inspectionMetrics',
    findings: 'findings',
    waysOfWorking: 'waysOfWorking',
    importIntoProject: 'jiraImport',
    importWithoutProject: 'importStart',
    projectSettings: 'projectSettings',
    newProject: 'newProject',
    instanceSettings: 'instanceSettings',
    profile: 'profile',
    projectSettingsIndex: 'projectSettingsIndex',
  });
});

const metricsView = inspectionView as InspectionMetricsViewDto;

test.each(['overview', 'leadtime', 'period', 'quality', 'cost', 'json'] as const)(
  'inspectionMetricsSlots_WhenViewIs_%s_ShouldMountOnlyThatSlot',
  (name) => {
    const slots = inspectionMetricsSlots(
      project,
      metricsView,
      new URLSearchParams(`view=${name}&range=quarter`),
      vi.fn(),
    );
    expect(Object.keys(slots)).toEqual([name]);
    expect(slots[name]).toMatchObject({
      project,
      view: metricsView,
      query: {
        view: name,
        range: 'quarter',
        cut: 'none',
        period: null,
        select: null,
        tab: 'tasks',
      },
    });
  },
);

test('inspectionMetricsSlots_WhenViewMissingOrUnknown_ShouldMountOverview', () => {
  expect(
    Object.keys(inspectionMetricsSlots(project, metricsView, new URLSearchParams(), vi.fn())),
  ).toEqual(['overview']);
  expect(
    Object.keys(
      inspectionMetricsSlots(project, metricsView, new URLSearchParams('view=tokens'), vi.fn()),
    ),
  ).toEqual(['overview']);
});

test('inspectionMetricsSlots_WhenViewChanged_ShouldWriteTheAddressKeepingTheItemAsANewEntry', () => {
  const setParams = vi.fn();
  const slots = inspectionMetricsSlots(
    project,
    metricsView,
    new URLSearchParams('view=leadtime&cut=who&item=SHIP-7&junk=1'),
    setParams,
  );
  slots.leadtime?.onQueryChange({ view: 'period', period: 's-23', select: 'SHIP-194' });
  const [next, options] = setParams.mock.calls[0] as [URLSearchParams, { replace: boolean }];
  expect(next.toString()).toBe('view=period&cut=who&p=s-23&select=SHIP-194&item=SHIP-7');
  expect(options).toEqual({ replace: false });
});

test.each([
  ['a new period', { period: 's-24' }, false],
  ['a new view', { view: 'leadtime' }, false],
  ['a selected task only', { select: 'SHIP-200' }, true],
  ['a range and tab only', { range: 'all', tab: 'features' }, true],
] as const)('inspectionMetricsSlots_WhenPatchIs_%s_ShouldReplace_%s', (_name, patch, replace) => {
  const setParams = vi.fn();
  const slots = inspectionMetricsSlots(
    project,
    metricsView,
    new URLSearchParams('view=period&p=s-23&select=SHIP-194&item=SHIP-7'),
    setParams,
  );
  slots.period?.onQueryChange(patch);
  const [next, options] = setParams.mock.calls[0] as [URLSearchParams, { replace: boolean }];
  expect(next.get('item')).toBe('SHIP-7');
  expect(options).toEqual({ replace });
});

test('meetingsSlots_WhenGivenTheProject_ShouldPassItToBothSlots', () => {
  expect(meetingsSlots(project)).toEqual({
    meetingsFilters: { project },
    meetingsList: { project },
  });
  expect(pageRouteIds.meetings).toBe('meetings');
});

test('meetingSlots_WhenGivenTheKey_ShouldPassProjectAndKeyToEverySlot', () => {
  const slots = meetingSlots(project, 'SHIP-2400');
  expect(Object.keys(slots)).toEqual([
    'meetingHeader',
    'meetingSummary',
    'meetingSummaryEditor',
    'meetingAttendees',
    'meetingLinksPanel',
    'meetingAttachments',
    'meetingTranscript',
    'meetingUnlinked',
    'meetingDiscussion',
    'meetingHistory',
  ]);
  for (const props of Object.values(slots)) {
    expect(props).toEqual({ project, meetingKey: 'SHIP-2400' });
  }
  expect(pageRouteIds.meeting).toBe('meeting');
});

test.each([
  ['', null],
  ['installation=', null],
  ['installation=a.example', 'a.example'],
] as const)('findingsViewProps_WhenAddressIs_%s_ShouldPassTheInstallation', (search, expected) => {
  const props = findingsViewProps(project, new URLSearchParams(search), vi.fn());
  expect(props.project).toBe(project);
  expect(props.installation).toBe(expected);
});

test.each([
  ['b.example', 'installation=b.example&item=SHIP-1'],
  [null, 'item=SHIP-1'],
] as const)('findingsViewProps_WhenInstallationBecomes_%s_ShouldReplace_%s', (chosen, expected) => {
  const setParams = vi.fn();
  const params = new URLSearchParams('installation=a.example&item=SHIP-1');
  findingsViewProps(project, params, setParams).onInstallation(chosen);
  expect(setParams).toHaveBeenCalledExactlyOnceWith(expect.anything(), { replace: true });
  expect(String(setParams.mock.calls[0][0])).toBe(expected);
});
