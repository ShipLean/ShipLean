// Every screen's address, in one place. Pages, the shell, links and the real-time client all go through this file, so
// a path changes here and nowhere else.
//
// The scheme:
//   Install level (no project; the crumbs start at "ShipLean"):
//     /login                      sign in            ?returnUrl=<path> is where to go afterwards
//     /projects/new               new project
//     /instance/:tab              instance settings  tab: general | users | projects | integrations | analytics | agents | backups
//     /profile                    your profile
//     /import                     Jira import with no project yet (the stepper creates or picks one)
//     /authorize                  connect an agent  ?request=<id> is the pending authorize request
//     /mobile/sign-in             confirm signing in the phone app  ?challenge=&state=&device= (no shell)
//   Project level (everything under /p/:key, the project key; the crumbs start at the key):
//     /p/:key/backlogs/stories    ?mode=list|planning|tree (list when absent)
//     /p/:key/backlogs/features   ?mode=list|tree   (the Features level; list when absent)
//     /p/:key/backlogs/epics      ?mode=            (the Epics level)
//     /p/:key/items/:itemKey      one work item, itemKey like SHIP-141   ?addLink=causedBy (its link picker open, preset to Caused by)
//     /p/:key/items/:itemKey/attachments/:attachmentId   one attachment of that item, opened on its own page
//     /p/:key/items/:itemKey/runs/:runId   one agent run of that item, full width   ?turn=&errorsOnly=&row=&q=
//     /p/:key/items/:itemKey/changes   ?commit=<commitId>&file=<path>&layout=split  (a Task or Bug's commits, diff and code comments)
//     /p/:key/items/:itemKey/board   ?settings=   (the Feature board of a Feature; the Taskboard settings dialog's section)
//     /p/:key/boards/stories      ?settings=        (the board settings dialog's section, closed when absent)
//     /p/:key/boards/features     ?settings=
//     /p/:key/boards/epics        ?settings=
//     /p/:key/sprints             all sprints
//     /p/:key/sprints/:sprintId/backlog | capacity | retro
//     /p/:key/sprints/:sprintId/taskboard   ?settings=   (the Taskboard settings dialog's section)
//     /p/:key/retros              Retrospectives search   ?q=&sprint=&category=&theme=&level=&role=&recurring=&selected=&noSprint=&decision=&unthemed=
//     /p/:key/retros/features     Retrospectives by Feature
//     /p/:key/retros/items/:itemKey   one item's retros   ?retro=&decide=open&point=
//     /p/:key/retros/insights     Retrospective insights  ?view=themes|actions|impact&range=6|3|all|w6|w12
//     /p/:key/meetings            Meetings list  ?from=&to=&attendee=&unlinked=&words= (only when the project has Meetings on)
//     /p/:key/meetings/:meetingKey   one meeting, meetingKey like SHIP-2400 (/items/:itemKey of a meeting redirects here)
//     /p/:key/rituals             Rituals list (only when the project has Rituals on)
//     /p/:key/rituals/new         a new ritual  ?starter=dependencyCheck|stalePullRequests|backlogTidy
//     /p/:key/rituals/:ritualId   one ritual and its runs  ?run=<runId> (the run open)
//     /p/:key/rituals/:ritualId/edit   the ritual's form
//     /p/:key/design/mockups     Design › Mock-ups: every Feature's marked screens  ?label=proposed|inProgress|shipped|dropped (only when the project has Design on)
//     /p/:key/design/mockups/:itemKey   one Feature's mock-ups  ?file=<name>&view=page|pictures
//     /p/:key/inspection          Inspection (desktop only)  ?view=overview|leadtime|period|quality|json&range=&cut=&p=&select=&tab=tasks|features
//     /p/:key/findings            Findings: what people and agents use in the project's apps  ?installation=<host> (all when absent; the
//                                 menu item only while the project has Findings on)
//     /p/:key/ways-of-working     Ways of working: the project's agent prompts  ?prompt=<key> (the prompt open, like planReviewer)
//     /p/:key/import              Jira import
//     /p/:key/settings/:tab       tab: general | states | members | sprints | integrations | demos | inspection | rituals
//                                 (/p/:key/settings/prompts, the old Prompts tab, redirects to Ways of working keeping ?prompt=)
//     /p/:key/settings            the settings index on a phone (each pane a sub-page); above 900px it goes to General
//   The three backlogs also take ?new=epic|feature|story|bug|action: the new-item row (or dialog) open with that type, see newItemPath.
//   Every project-level route also takes ?item=<itemKey>: that work item open in a modal over the screen.
//
// A route id is also the screen id presence is reported by. Ids and paths are stable: later work mounts pages on
// them and does not rename them.

export const backlogModes = ['list', 'planning', 'tree'] as const;
export type BacklogMode = (typeof backlogModes)[number];

// The backlog level a backlog or board shows.
export type Level = 'stories' | 'features' | 'epics';

// The types a Create action can start; tasks are made under a parent, so they have no link.
export const NEW_ITEM_KINDS = ['epic', 'feature', 'story', 'bug', 'action'] as const;
export type NewItemKind = (typeof NEW_ITEM_KINDS)[number];

// The link types the work item page can open its link picker preset to (?addLink=).
export const ADD_LINK_TYPES = ['causedBy'] as const;
export type AddLinkType = (typeof ADD_LINK_TYPES)[number];

export const projectSettingsTabs = [
  'general',
  'states',
  'members',
  'sprints',
  'integrations',
  'demos',
  'inspection',
  'rituals',
] as const;
export type ProjectSettingsTab = (typeof projectSettingsTabs)[number];

// A settings pane's name: its tab, the phone index row and the pane's crumb (SHIP › Settings › States).
export const projectSettingsTabLabels: Record<ProjectSettingsTab, string> = {
  general: 'General',
  states: 'States',
  members: 'Members',
  sprints: 'Sprints & forecast',
  integrations: 'Integrations',
  demos: 'Demos',
  inspection: 'Inspection',
  rituals: 'Rituals',
};

export const instanceSettingsTabs = [
  'general',
  'users',
  'projects',
  'integrations',
  'analytics',
  'inspection',
  'agents',
  'backups',
] as const;
export type InstanceSettingsTab = (typeof instanceSettingsTabs)[number];

interface ProjectParams {
  key: string;
}
interface SprintParams extends ProjectParams {
  sprintId: string;
}

export interface RouteParams {
  login: Record<string, never>;
  newProject: Record<string, never>;
  instanceSettings: { tab: InstanceSettingsTab };
  profile: Record<string, never>;
  importStart: Record<string, never>;
  storiesBacklog: ProjectParams;
  featuresBacklog: ProjectParams;
  epicsBacklog: ProjectParams;
  workItem: ProjectParams & { itemKey: string };
  workItemAttachment: ProjectParams & { itemKey: string; attachmentId: string };
  agentRun: ProjectParams & { itemKey: string; runId: string };
  taskChanges: ProjectParams & { itemKey: string };
  featureBoard: ProjectParams & { itemKey: string };
  featureTimeline: ProjectParams & { itemKey: string };
  featureDemo: ProjectParams & { itemKey: string };
  taskBoards: ProjectParams;
  noFeatureBoard: ProjectParams;
  storiesBoard: ProjectParams;
  featuresBoard: ProjectParams;
  epicsBoard: ProjectParams;
  sprints: ProjectParams;
  sprintBacklog: SprintParams;
  taskboard: SprintParams;
  capacity: SprintParams;
  sprintRetro: SprintParams;
  sprintDemo: SprintParams;
  retros: ProjectParams;
  retroFeatures: ProjectParams;
  retroItem: ProjectParams & { itemKey: string };
  retroInsights: ProjectParams;
  meetings: ProjectParams;
  meeting: ProjectParams & { meetingKey: string };
  rituals: ProjectParams;
  ritualNew: ProjectParams;
  ritual: ProjectParams & { ritualId: string };
  ritualEdit: ProjectParams & { ritualId: string };
  designOverview: ProjectParams;
  designTokens: ProjectParams;
  designMockups: ProjectParams;
  designMockup: ProjectParams & { itemKey: string };
  inspectionMetrics: ProjectParams;
  findings: ProjectParams;
  waysOfWorking: ProjectParams;
  jiraImport: ProjectParams;
  projectSettings: ProjectParams & { tab: ProjectSettingsTab };
  authorize: Record<string, never>;
  mobileSignIn: Record<string, never>;
  projectSettingsIndex: ProjectParams;
}

export type RouteId = keyof RouteParams;

// The query string a route understands; anything else is dropped on build and parse.
export interface RouteQuery {
  mode?: BacklogMode;
  settings?: string;
  returnUrl?: string;
  request?: string;
  // The phone app's sign-in handoff (core handoff.ts): PKCE challenge, state and the device's name.
  challenge?: string;
  state?: string;
  device?: string;
  // A work item open in a modal over a project page (its key, like SHIP-12). Only project-level routes carry it.
  item?: string;
  // The work item page opens its link picker preset to this link type (SHIP-1398 QK6: 'causedBy', from Inspection's bug list).
  addLink?: AddLinkType;
  // The backlogs open their new-item row (or dialog) with this type, then drop it from the address.
  new?: NewItemKind;
  // The Changes page: the commit shown (a work_item_commit id; all commits when absent), the file open, and the diff layout ('split'; unified when absent).
  commit?: string;
  file?: string;
  // Design › Mock-ups: the label filter of the list (proposed, inProgress, shipped or dropped; all when absent).
  label?: string;
  // Design › Mock-ups, a design under review: the comment selected on open (an Inbox link).
  comment?: string;
  // Design › Overview: the tier whose checks are listed (DS1 to DS4).
  tier?: string;
  layout?: string;
  // Retrospective search filters (all text; the panel validates them), the open retro, and the insights view and range.
  q?: string;
  sprint?: string;
  category?: string;
  theme?: string;
  level?: string;
  role?: string;
  recurring?: string;
  selected?: string;
  view?: string;
  range?: string;
  // Retro search: only points with no sprint, a decision, only unthemed points.
  noSprint?: string;
  decision?: string;
  unthemed?: string;
  // The run page's zoomed turn number, errors-only switch ('true'), selected row id (q, above, is its find box).
  turn?: string;
  errorsOnly?: string;
  row?: string;
  // The retro open on an item's retro screen.
  retro?: string;
  // 'open' puts the screen in decide mode; `point` is the point to highlight. The sprint Retro tab and the item screen both take them.
  decide?: string;
  point?: string;
  // The sprint Retro tab's Written by filter (all | agents | people).
  writtenBy?: string;
  // The Feature timeline's options: grouping, zoom, dependency arrows, critical path, the selected item, and where it was opened from.
  group?: string;
  zoom?: string;
  deps?: string;
  cp?: string;
  select?: string;
  from?: string;
  // The sprint Retro tab's category tile at touch (wentWell | wentBadly | improve | notInPlan).
  cat?: string;
  // Inspection (view, range and select above): the split, the sprint open (its id) and that sprint's tab.
  cut?: string;
  p?: string;
  tab?: string;
  // Findings: the one installation shown (its host, like a.example or a.example:8443); all when absent.
  installation?: string;
  // Ways of working: the prompt open (its key, like planReviewer).
  prompt?: string;
  // The Meetings list's filters (from, above, is the start; the others are text the list validates).
  to?: string;
  attendee?: string;
  unlinked?: string;
  words?: string;
  // Rituals: the starter a new ritual opens with (dependencyCheck, stalePullRequests or backlogTidy), and the run open on a ritual.
  starter?: string;
  run?: string;
  // Instance settings › Agents: the runs list's connection (its id) and kind of run; words, state and run, above, are its search, state and open run.
  connection?: string;
  kind?: string;
}

interface RouteDef<I extends RouteId> {
  // Segments of the path; ":name" is a parameter.
  pattern: string;
  query: readonly (keyof RouteQuery)[];
  // True for pages that belong to the install or to you: crumbs start at "ShipLean" and there is no Live dot.
  installLevel: boolean;
  // The crumbs after the project key (or "ShipLean").
  crumbs: (params: RouteParams[I], query: RouteQuery) => string[];
}

// The planning mode is its own crumb, as the design draws it; an open board settings dialog adds Settings.
const withMode = (crumbs: string[], query: RouteQuery) =>
  query.mode === 'planning' ? [...crumbs, 'Planning'] : crumbs;
const withSettings = (crumbs: string[], query: RouteQuery) =>
  query.settings ? [...crumbs, 'Settings'] : crumbs;

const routeDefs: { [I in RouteId]: RouteDef<I> } = {
  login: { pattern: '/login', query: ['returnUrl'], installLevel: true, crumbs: () => ['Sign in'] },
  newProject: {
    pattern: '/projects/new',
    query: [],
    installLevel: true,
    crumbs: () => ['New project'],
  },
  instanceSettings: {
    pattern: '/instance/:tab',
    query: ['words', 'connection', 'kind', 'state', 'run'],
    installLevel: true,
    crumbs: () => ['Instance settings'],
  },
  profile: { pattern: '/profile', query: [], installLevel: true, crumbs: () => ['Your profile'] },
  importStart: {
    pattern: '/import',
    query: [],
    installLevel: true,
    crumbs: () => ['Jira import'],
  },
  storiesBacklog: {
    pattern: '/p/:key/backlogs/stories',
    query: ['mode', 'item', 'new'],
    installLevel: false,
    crumbs: (_p, q) => withMode(['Backlogs', 'Stories'], q),
  },
  featuresBacklog: {
    pattern: '/p/:key/backlogs/features',
    query: ['mode', 'item', 'new'],
    installLevel: false,
    crumbs: (_p, q) => withMode(['Backlogs', 'Features'], q),
  },
  epicsBacklog: {
    pattern: '/p/:key/backlogs/epics',
    query: ['mode', 'item', 'new'],
    installLevel: false,
    crumbs: (_p, q) => withMode(['Backlogs', 'Epics'], q),
  },
  workItem: {
    pattern: '/p/:key/items/:itemKey',
    query: ['item', 'addLink'],
    installLevel: false,
    crumbs: (p) => ['Backlogs', p.itemKey],
  },
  // The run page of an agent run (SHIP-1463). `turn` zooms to one turn, `errorsOnly` is 'true' when on, `row` is the
  // selected row and `q` the find-a-span text.
  agentRun: {
    pattern: '/p/:key/items/:itemKey/runs/:runId',
    query: ['turn', 'errorsOnly', 'row', 'q'],
    installLevel: false,
    crumbs: (p) => ['Backlogs', p.itemKey, 'Agent run'],
  },
  // The attachment crumb says "Attachment" until the page that knows the file's name replaces it.
  workItemAttachment: {
    pattern: '/p/:key/items/:itemKey/attachments/:attachmentId',
    query: ['item'],
    installLevel: false,
    crumbs: (p) => ['Backlogs', p.itemKey, 'Attachment'],
  },
  taskChanges: {
    pattern: '/p/:key/items/:itemKey/changes',
    query: ['commit', 'file', 'layout', 'item'],
    installLevel: false,
    crumbs: (p) => ['Backlogs', p.itemKey, 'Changes'],
  },
  featureBoard: {
    pattern: '/p/:key/items/:itemKey/board',
    query: ['settings', 'item'],
    installLevel: false,
    crumbs: (p, q) => withSettings(['Backlogs', p.itemKey, 'Feature board'], q),
  },
  featureTimeline: {
    pattern: '/p/:key/items/:itemKey/timeline',
    query: ['group', 'zoom', 'deps', 'cp', 'select', 'view', 'from'],
    installLevel: false,
    crumbs: (p) => ['Backlogs', p.itemKey, 'Timeline'],
  },
  featureDemo: {
    pattern: '/p/:key/items/:itemKey/demo',
    query: [],
    installLevel: false,
    crumbs: (p) => ['Backlogs', p.itemKey, 'Demo'],
  },
  taskBoards: {
    pattern: '/p/:key/task-boards',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Task boards'],
  },
  noFeatureBoard: {
    pattern: '/p/:key/task-boards/none',
    query: ['settings', 'item'],
    installLevel: false,
    crumbs: (_p, q) => withSettings(['Task boards', 'No Feature'], q),
  },
  storiesBoard: {
    pattern: '/p/:key/boards/stories',
    query: ['settings', 'item'],
    installLevel: false,
    crumbs: (_p, q) => withSettings(['Boards', 'Stories'], q),
  },
  featuresBoard: {
    pattern: '/p/:key/boards/features',
    query: ['settings', 'item'],
    installLevel: false,
    crumbs: (_p, q) => withSettings(['Boards', 'Features'], q),
  },
  epicsBoard: {
    pattern: '/p/:key/boards/epics',
    query: ['settings', 'item'],
    installLevel: false,
    crumbs: (_p, q) => withSettings(['Boards', 'Epics'], q),
  },
  sprints: {
    pattern: '/p/:key/sprints',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Sprints', 'All sprints'],
  },
  // The sprint crumb says "Sprint" until the page that knows the sprint's name replaces it.
  sprintBacklog: {
    pattern: '/p/:key/sprints/:sprintId/backlog',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Sprints', 'Sprint', 'Backlog'],
  },
  taskboard: {
    pattern: '/p/:key/sprints/:sprintId/taskboard',
    query: ['settings', 'item'],
    installLevel: false,
    crumbs: (_p, q) => withSettings(['Sprints', 'Sprint', 'Taskboard'], q),
  },
  capacity: {
    pattern: '/p/:key/sprints/:sprintId/capacity',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Sprints', 'Sprint', 'Capacity'],
  },
  sprintRetro: {
    pattern: '/p/:key/sprints/:sprintId/retro',
    query: ['decide', 'point', 'view', 'writtenBy', 'item', 'cat'],
    installLevel: false,
    crumbs: () => ['Sprints', 'Sprint', 'Retro'],
  },
  sprintDemo: {
    pattern: '/p/:key/sprints/:sprintId/demo',
    query: [],
    installLevel: false,
    crumbs: () => ['Sprints', 'Sprint', 'Demo'],
  },
  retros: {
    pattern: '/p/:key/retros',
    query: [
      'q',
      'sprint',
      'category',
      'theme',
      'level',
      'role',
      'recurring',
      'selected',
      'noSprint',
      'decision',
      'unthemed',
      'item',
    ],
    installLevel: false,
    crumbs: () => ['Retrospectives', 'Search'],
  },
  retroFeatures: {
    pattern: '/p/:key/retros/features',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Retrospectives', 'Features'],
  },
  retroItem: {
    pattern: '/p/:key/retros/items/:itemKey',
    query: ['retro', 'decide', 'point', 'item'],
    installLevel: false,
    crumbs: (p) => ['Retrospectives', 'Features', p.itemKey],
  },
  retroInsights: {
    pattern: '/p/:key/retros/insights',
    query: ['view', 'range', 'item'],
    installLevel: false,
    crumbs: () => ['Retrospectives', 'Insights'],
  },
  // Meetings (SHIP-2339): the list and one meeting.
  meetings: {
    pattern: '/p/:key/meetings',
    query: ['from', 'to', 'attendee', 'unlinked', 'words', 'item'],
    installLevel: false,
    crumbs: () => ['Meetings'],
  },
  meeting: {
    pattern: '/p/:key/meetings/:meetingKey',
    query: ['item'],
    installLevel: false,
    crumbs: (p) => ['Meetings', p.meetingKey],
  },
  // Design: Overview and Tokens read the project's design system; Mock-ups (SHIP-2473) are the list and one Feature's viewer.
  // Rituals (SHIP-2676): the list, a new ritual, one ritual with its runs, and its form. `ritualNew` comes before `ritual`, so
  // "new" is never read as a ritual's id.
  rituals: {
    pattern: '/p/:key/rituals',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Rituals'],
  },
  ritualNew: {
    pattern: '/p/:key/rituals/new',
    query: ['starter', 'item'],
    installLevel: false,
    crumbs: () => ['Rituals', 'New ritual'],
  },
  // The ritual crumb says "Ritual" until a page that knows the name replaces it.
  ritual: {
    pattern: '/p/:key/rituals/:ritualId',
    query: ['run', 'item'],
    installLevel: false,
    crumbs: () => ['Rituals', 'Ritual'],
  },
  ritualEdit: {
    pattern: '/p/:key/rituals/:ritualId/edit',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Rituals', 'Ritual', 'Edit'],
  },
  designOverview: {
    pattern: '/p/:key/design',
    query: ['tier', 'item'],
    installLevel: false,
    crumbs: () => ['Design', 'Overview'],
  },
  designTokens: {
    pattern: '/p/:key/design/tokens',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Design', 'Tokens'],
  },
  designMockups: {
    pattern: '/p/:key/design/mockups',
    query: ['label', 'item'],
    installLevel: false,
    crumbs: () => ['Design', 'Mock-ups'],
  },
  designMockup: {
    pattern: '/p/:key/design/mockups/:itemKey',
    query: ['file', 'view', 'item', 'comment'],
    installLevel: false,
    crumbs: (p) => ['Design', 'Mock-ups', p.itemKey],
  },
  // Inspection (SHIP-1398): one page, the view in ?view=; inspectionMetricsQuery.ts reads and validates the rest.
  inspectionMetrics: {
    pattern: '/p/:key/inspection',
    query: ['view', 'range', 'cut', 'p', 'select', 'tab', 'item'],
    installLevel: false,
    crumbs: (_p, q) => [
      'Inspection',
      q.view === 'leadtime' || q.view === 'period'
        ? 'Lead time'
        : q.view === 'quality'
          ? 'Quality'
          : q.view === 'cost'
            ? 'Cost'
            : 'Overview',
    ],
  },
  findings: {
    pattern: '/p/:key/findings',
    query: ['installation', 'item'],
    installLevel: false,
    crumbs: () => ['Findings'],
  },
  // Ways of working (SHIP-2280): the project's agent prompts, the open one in ?prompt=.
  waysOfWorking: {
    pattern: '/p/:key/ways-of-working',
    query: ['prompt', 'item'],
    installLevel: false,
    crumbs: () => ['Ways of working'],
  },
  jiraImport: {
    pattern: '/p/:key/import',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Jira import'],
  },
  projectSettings: {
    pattern: '/p/:key/settings/:tab',
    query: ['item'],
    installLevel: false,
    crumbs: (p) => ['Settings', projectSettingsTabLabels[p.tab]],
  },
  authorize: {
    pattern: '/authorize',
    query: ['request'],
    installLevel: true,
    crumbs: () => ['Connect an agent'],
  },
  mobileSignIn: {
    pattern: '/mobile/sign-in',
    query: ['challenge', 'state', 'device'],
    installLevel: true,
    crumbs: () => ['Sign in to the app'],
  },
  // The tab-less settings address: the pane index on a phone, General above 900px (the page redirects).
  projectSettingsIndex: {
    pattern: '/p/:key/settings',
    query: ['item'],
    installLevel: false,
    crumbs: () => ['Settings'],
  },
};

export const routeIds = Object.keys(routeDefs) as RouteId[];

type AnyDef = RouteDef<RouteId> & { crumbs: (params: never, query: RouteQuery) => string[] };
const defOf = (id: RouteId) => routeDefs[id] as AnyDef;

// The old Prompts tab's address (SHIP-2280 D9): docs and agent text link to it, so the route table redirects it to Ways of
// working, keeping ?prompt=. It is no route of its own: nothing renders there.
export const oldPromptsSettingsPattern = '/p/:key/settings/prompts';

// The router pattern of a route ("/p/:key/sprints/:sprintId/taskboard"), for the route table.
export function routePattern(id: RouteId): string {
  return routeDefs[id].pattern;
}

export function routePath<I extends RouteId>(
  id: I,
  params: RouteParams[I],
  query: RouteQuery = {},
): string {
  const values = params as Record<string, string>;
  const def = defOf(id);
  const path = def.pattern
    .split('/')
    .map((segment) =>
      segment.startsWith(':') ? encodeURIComponent(values[segment.slice(1)]) : segment,
    )
    .join('/');
  const search = new URLSearchParams();
  for (const name of def.query) {
    const value = query[name];
    if (value !== undefined && !(name === 'item' && value === '')) search.set(name, value);
  }
  const text = search.toString();
  return text === '' ? path : `${path}?${text}`;
}

export interface MatchedRoute<I extends RouteId = RouteId> {
  id: I;
  params: RouteParams[I];
  query: RouteQuery;
}

function matchPattern(pattern: string, pathname: string): Record<string, string> | undefined {
  const want = pattern.split('/');
  const have = pathname.replace(/\/+$/, '').split('/');
  if (want.length !== have.length) return undefined;
  const params: Record<string, string> = {};
  for (let i = 0; i < want.length; i++) {
    if (want[i].startsWith(':')) {
      if (have[i] === '') return undefined;
      try {
        params[want[i].slice(1)] = decodeURIComponent(have[i]);
      } catch {
        return undefined;
      }
    } else if (want[i] !== have[i]) return undefined;
  }
  return params;
}

const oneOf = <T extends string>(values: readonly T[], value: string | undefined) =>
  values.find((v) => v === value);

function parseQuery(def: AnyDef, search: string): RouteQuery {
  const raw = new URLSearchParams(search);
  const query: RouteQuery = {};
  for (const name of def.query) {
    const value = raw.get(name);
    if (value === null || (name === 'item' && value === '')) continue;
    if (name === 'mode') {
      const mode = oneOf(backlogModes, value);
      if (mode !== undefined) query.mode = mode;
    } else if (name === 'new') {
      const kind = oneOf(NEW_ITEM_KINDS, value);
      if (kind !== undefined) query.new = kind;
    } else if (name === 'addLink') {
      const type = oneOf(ADD_LINK_TYPES, value);
      if (type !== undefined) query.addLink = type;
    } else query[name] = value;
  }
  return query;
}

// Which screen an address is. Undefined when it is none of them (or a tab the screen doesn't have).
export function matchRoute(pathname: string, search = ''): MatchedRoute | undefined {
  for (const id of routeIds) {
    const def = defOf(id);
    const params = matchPattern(def.pattern, pathname);
    if (params === undefined) continue;
    if ('tab' in params) {
      const tabs: readonly string[] =
        id === 'instanceSettings' ? instanceSettingsTabs : projectSettingsTabs;
      if (!tabs.includes(params.tab)) return undefined;
    }
    return { id, params, query: parseQuery(def, search) } as MatchedRoute;
  }
  return undefined;
}

export function isInstanceLevel(id: RouteId): boolean {
  return routeDefs[id].installLevel;
}

// The breadcrumb trail: the project key (or "ShipLean" for install-level pages), then the screen's crumbs.
export function crumbTrail<I extends RouteId>(
  id: I,
  params: RouteParams[I],
  query: RouteQuery = {},
): string[] {
  const def = routeDefs[id] as unknown as RouteDef<I>;
  const root = def.installLevel ? 'ShipLean' : (params as ProjectParams).key;
  return [root, ...def.crumbs(params, query)];
}

const NEW_ITEM_BACKLOG = {
  epic: 'epicsBacklog',
  feature: 'featuresBacklog',
  story: 'storiesBacklog',
  bug: 'storiesBacklog',
  action: 'storiesBacklog',
} as const satisfies Record<NewItemKind, RouteId>;

// The backlog that creates an item of this kind: the Create actions in quick search link here.
export function newItemPath(key: string, kind: NewItemKind): string {
  return routePath(NEW_ITEM_BACKLOG[kind], { key }, { new: kind });
}
