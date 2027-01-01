# Navigation: routes, pages and slots

The address of every screen is in `src/ShipLean.Client/src/routes.ts` (ids, paths, query, crumbs). `AppRoutes.tsx` is the route table; it builds each path from `routePattern(id)`, so a path changes in `routes.ts` and nowhere else. Link with `routePath(id, params, query)`, never a hand-written string.

## Routes

`/login` is outside the shell. Everything else renders inside `<Shell />` (top bar, side menu) with the page in its outlet. `/` is `RootRedirect`.

| Level | Route id | Path | Query |
|---|---|---|---|
| Install | `newProject` | `/projects/new` | |
| Install | `instanceSettings` | `/instance/:tab` (general, users, projects) | |
| Install | `profile` | `/profile` | |
| Install | `importStart` | `/import` | |
| Install | `authorize` | `/authorize` | `request` |
| Project | `storiesBacklog`, `featuresBacklog`, `epicsBacklog` | `/p/:key/backlogs/{stories,features,epics}` | `mode` (list, planning, tree) |
| Project | `workItem` | `/p/:key/items/:itemKey` | |
| Project | `workItemAttachment` | `/p/:key/items/:itemKey/attachments/:attachmentId` | |
| Project | `featureBoard` | `/p/:key/items/:itemKey/board` | `?settings=` |
| Project | `featureTimeline` | `/p/:key/items/:itemKey/timeline` | `group`, `zoom`, `deps`, `cp`, `select`, `view`, `from` |
| Project | `featureDemo` | `/p/:key/items/:itemKey/demo` | |
| Project | `taskBoards` | `/p/:key/task-boards` | |
| Project | `noFeatureBoard` | `/p/:key/task-boards/none` | `?settings=` |
| Project | `storiesBoard`, `featuresBoard`, `epicsBoard` | `/p/:key/boards/{stories,features,epics}` | `settings` |
| Project | `sprints` | `/p/:key/sprints` | |
| Project | `sprintBacklog`, `capacity`, `sprintRetro`, `sprintDemo` | `/p/:key/sprints/:sprintId/{backlog,capacity,retro,demo}` | `sprintRetro` takes `decide` (open), `point`, `view` (category, item) and `writtenBy` (all, agents, people) |
| Project | `retros` | `/p/:key/retros` | `q`, `sprint`, `category`, `theme`, `level`, `role`, `recurring`, `selected`, `noSprint`, `decision`, `unthemed` (the search filters and the open retro). With sprints off, `sprint` and `noSprint` stay in the address and are not used |
| Project | `retroFeatures` | `/p/:key/retros/features` | `show` (open, waiting), `q` |
| Project | `retroItem` | `/p/:key/retros/items/:itemKey` | `retro` (the open retro), `decide` (open), `point` (the point to highlight) |
| Project | `retroInsights` | `/p/:key/retros/insights` | `view` (themes, actions, impact), `range` (6, 3, all, w6, w12). With sprints off only w6 and w12 are offered, and 6, 3 and all are read as w6 |
| Project | `designOverview` | `/p/:key/design` | `tier` (DS1 to DS4), `item`. The tier and checks of the repository's design system. Only when the project has Design on; otherwise the page shows "Design is off" |
| Project | `designTokens` | `/p/:key/design/tokens` | `item`. Colours, logo and type of the design system. Same gate |
| Project | `designMockups` | `/p/:key/design/mockups` | `label` (proposed, inProgress, shipped, dropped; all when absent). Only when the project has Design on (Settings › General); otherwise the page shows "Design is off" |
| Project | `designMockup` | `/p/:key/design/mockups/:itemKey` | `file` (the HTML page open, by name), `view` (page, pictures). Crumbs: Design › Mock-ups › the Feature key; the side menu lights Design › Mock-ups. Picking another project falls back to the Mock-ups list |
| Project | `inspectionMetrics` | `/p/:key/inspection` (desktop only, in `TouchExemptRoutes`) | `view` (overview, leadtime, period, json; overview when absent), `range` (last6, quarter, lastQuarter, all), `cut` (none, feature, who), `p` (the open sprint's id), `select` (a task key in that sprint), `tab` (tasks, features); `features/inspectionMetrics/inspectionMetricsQuery.ts` reads and writes them |
| Project | `taskboard` | `/p/:key/sprints/:sprintId/taskboard` | `settings` |
| Project | `jiraImport` | `/p/:key/import` | |
| Project | `findings` | `/p/:key/findings` (side menu, between Inspection and Ways of working, only while the project has Findings on) | `installation` (the one installation shown, by its host; all when absent). Picking another project drops it |
| Project | `waysOfWorking` | `/p/:key/ways-of-working` (side menu, under Inspection, and Findings when it is on, and above Jira import; `/p/:key/settings/prompts` redirects here, keeping `prompt`) | `prompt` (a prompt key, `guide`, `planReviewer`…): the prompt open, set by picking a stage or chip, default the first |
| Project | `rituals` | `/p/:key/rituals` (side menu, only while the project has Rituals on; the item carries the mark for runs that need an admin, see [rituals.md](rituals.md#the-mark-in-the-side-menu)) | |
| Project | `ritualNew` | `/p/:key/rituals/new` | `starter` (the starter that fills the form) |
| Project | `ritual` | `/p/:key/rituals/:ritualId` | `run` (the run open) |
| Project | `ritualEdit` | `/p/:key/rituals/:ritualId/edit` | |
| Project | `projectSettings` | `/p/:key/settings/:tab` (general, states, members, sprints, integrations, demos, inspection, rituals) | `demos` takes `youtube` (pending, denied, error): where the browser lands after Google's consent screen, which the panel reads once and then removes |

An unknown address (under `/p/:key` or anywhere else, such as `/nowhere`), an unknown or inaccessible project key, a sprint id the project does not have and a tab that does not exist all show the not-found state (`pagesTestIds.notFound`).

## Projects without sprints

A project can have sprints turned off in its settings. Its side menu then has Task boards where Sprints was, below Boards. The Task boards list (`taskBoards`), the No Feature board (`noFeatureBoard`) and each Feature board (`featureBoard`) sit under that item: it is the one highlighted there, and their crumbs start with Task boards. With sprints on, the Feature board sits under Backlogs.

The sprint screens (`sprints` and everything under `/p/:key/sprints/:sprintId/`) redirect to Task boards, keeping an item open in the modal (`features/shell/SprintScreensOnly.tsx`). The redirect replaces the address, so Back skips the sprint screen. If sprints are turned off while a sprint screen is open and a form on it has unsaved changes, the screen stays until the changes are saved, discarded or closed.

The browser remembers each project's setting in local storage, so the menu and the sprint screens don't wait for the project list on the next page load. The redirect does wait for it. The list wins when it arrives.

## Pages

`src/pages/<Screen>Page.tsx`. A page resolves what the URL names, reports presence (`useScreenPresence(routeId)`) and lays out slots. It fetches only the project (`['projects', 'by-key', key]`) and, where a slot needs them, the sprints (`['projects', projectId, 'sprints']`); every other read belongs to a slot. A page holds no screen content.

- A page's slot wiring is a pure function beside it (`backlogSlots`, `boardSlots`, `workItemSlots`, `sprintsSlots`, `sprintBacklogSlots`, `taskboardSlots`, `capacitySlots`, `sprintRetroSlots`, `sprintDemoSlots`, `retrosSlots`, `retroInsightsSlots`, `importSlots`, `projectSettingsSlots`, `instanceSettingsSlots`; `pageRouteIds` has the presence ids). They return each slot's props (or `undefined` for a slot not mounted), and `pages/pageWiring.test.tsx` pins them. Filling a slot never means editing them.
- Data: the page renders its slots whenever it holds data. The not-found and load-failed states appear only while there is none, so a failed refetch never unmounts a slot.
- Retries: one policy for every query, the `QueryClient` default in `main.tsx` (`queries/retry.ts`): a 4xx answer is final, a network error or 5xx is retried up to three times. Do not set `retry` on a query.
- Router: `main.tsx` uses a data router (`createBrowserRouter([{ path: '*', element: <AppRoutes /> }])`) and the component test harness the same shape with `createMemoryRouter`, so a screen can use `useBlocker`.
- `ProjectScreen` (project page root: presence, project, not found), `SprintScreen` (also the sprint), `InstallScreen` (install-level root), `WithSprints` (reads the sprints for the part of a page that needs them).
- Sprint pages render `SprintHeader` above their slots: `full` on the Sprint backlog, Capacity and Retro, `slim` on the Taskboard. `SprintHeader` renders `sprintGoalEdit` and `closeSprint`; the page does not. The Retro page is the exception: its `sprintRetro` slot renders the `SprintHeader` itself (from the `header` props), so that at touch the four retro numbers can sit before the tabs through the header's optional `beforeTabs`.
- `?settings=` on the boards and the Taskboard: the page reads it as `section`; `onSectionChange(section)` sets it (replacing the history entry), `onClose()` removes it. The slot renders its dialog only while `section` is set. To open a dialog from elsewhere, link to `?settings=<section>` (for example `columns` or `fields`).
- `sprintGoalEdit`: the slot calls `onDone()` after the goal PATCH succeeds, having invalidated `['projects', projectId, 'sprints']`, and on Cancel or Escape. The header closes the editor and returns focus to its Edit button; the slot moves focus into its input when it mounts.
- Backlogs: Stories show `listMode`, `planningMode` or `treeMode` by `?mode=` (list when absent or invalid); Features and Epics show `levelBacklog`.
- Project settings: `settingsDraft` is the frame of **every** tab (tab list with dirty dots, the one Save and Discard header, Save jumping to the first error). The page passes it the content of the States, Integrations, Demos and Inspection tabs as `states`, `integrations`, `demos` and `inspection` (elements of `settingsStates`, `settingsIntegrations`, `settingsDemos` and `settingsInspection`), and the frame renders them on those tabs. The Demos and Inspection tabs have their own saves and take no part in the draft. The frame shares the draft with `settingsStates` through its own context.
- Work item: `form` is the page frame (header and fields strip across the full width, then the main column beside the rail, as `work-item.html` draws it). The page passes it `links`, `tasks`, `discussion` and `side` as elements; the frame puts Links at the top of the rail, then Side, and Tasks and Discussion in the main column.
- Instance settings: each tab mounts its own slot, with the `tab`.
- Inspection: the page reads the view model itself (`GET api/projects/{id}/inspection-metrics`, one request per screen, for the range, split and sprint in the address; a sprint and task only on the period view), shows `InspectionHeader` (title, the server's caveat, the Overview and Lead time tabs) over it, and mounts one slot, the view `?view=` names (`inspectionMetricsSlots`). While the read is pending it shows `inspectionMetricsTestIds.loading`; when it fails (404 or 500) `inspectionMetricsTestIds.error` with Retry. It posts `usage/inspection-metrics-viewed` once per view opened. What the views show and how the numbers are read: [inspection-metrics.md](inspection-metrics.md); the commit-time backfill: [runbooks/backfill-commit-times.md](runbooks/backfill-commit-times.md).

- Findings: `FindingsPage` is the frame and owns the address; the title band (`FindingsHeader`) belongs to the view. The page mounts `FindingsView` with `{ project, installation, onInstallation(installation) }`: `installation` is `?installation=` or null for all, and `onInstallation` writes it, keeping `item` and replacing the history entry. The view reads `GET api/projects/{id}/findings` and owns the header and the loading, error and turned-off states.

## Slots

`src/slots/<SlotName>Slot.tsx` exports `<SlotName>Slot` and `<SlotName>SlotProps`. One file per slot; a slot mounts its feature and the page is not edited to change what fills it. Each slot's root carries the `data-testid` from `pagesTestIds.slot<SlotName>` (`slot-<slotName>`); keep that id on the root so page-level tests still find it. `slot-sprintRetro` wraps only the Retro panel, not the sprint header. `Level` is `'stories' | 'features' | 'epics'`.

The five work item slots read the item through the query key `['projects', projectId, 'work-items', 'by-key', itemKey]`.

| Slot | Page | Props |
|---|---|---|
| `listMode` | Backlogs (stories, list) | `{ project, level, mode }` |
| `planningMode` | Backlogs (stories, planning) | `{ project, level, mode }` |
| `treeMode` | Backlogs (stories, tree) | `{ project, level, mode }` |
| `levelBacklog` | Backlogs (features, epics) | `{ project, level, mode }` |
| `form` | Work item | `{ project, itemKey, links, retro?, tasks, discussion, side: ReactNode }` (the frame; `retro` is the item's read-only Retrospective section, after the Repro steps and before `tasks`, and after Stories and bugs on a Feature; null shows none) |
| `links`, `tasks`, `discussion`, `side` | Work item, inside `form` | `{ project, itemKey }` |
| `attachment` | Attachment | `{ project, itemKey, attachmentId }` |
| `board` | Boards | `{ project, level }` |
| `boardSettings` | Boards | `{ project, level, section: string \| undefined, onSectionChange(section), onClose() }`; the slot renders `BoardSettingsDialog({ projectId: project.id, level, section, onSectionChange, onClose })`, which finds the board's id by level itself (through `['projects', projectId, 'boards']`) |
| `taskboard` | Taskboard | `{ project, sprint, sprints }` |
| `taskboardSettings` | Taskboard | `{ project, sprint, sprints, section, onSectionChange, onClose }` |
| `featureBoard` | Feature board | `{ project, itemKey }` |
| `featureTimeline` | Feature timeline | `{ project, itemKey, options, selected, onOptionsChange, onSelect }` |
| `featureBoardSettings` | Feature board | `{ project, itemKey, section, onSectionChange, onClose }` (the Taskboard's dialog) |
| `sprintsList`, `newSprintRail` | Sprints | `{ project, sprints }` |
| `capacity` | Capacity | `{ project, sprint, sprints }` |
| `sprintRetro` | Sprint Retro | `{ project, sprint, header }` (`header` is the full `SprintHeaderProps`); the slot renders `SprintHeader` and holds the open rail sheet and the touch `RetroNumbers` (passed to the header as `beforeTabs`), then mounts `SprintRetroPanel` with `{ project, sprint, sheet, onSheet }`, which reads the sprint's `SprintRetroDto` and gives each of its parts (`SprintRetroHeader`, `AddPoint`, `views/ByCategory`, `views/ByWorkItem`, `rail/RetroRail`) `{ project, sprint, retro }` |
| `retrosSearch` | Retrospectives › Search | `{ project }`; `RetrosSearchPanel` owns the filters in the address and gives `SearchFilters`, `SearchRows` and `SelectedRetro` `{ project, query, search, change(patch), select(retroId \| null) }` |
| `retroFeatures` | Retrospectives › Features | `{ project }`; `RetroFeaturesPanel` owns its address (`show`, `q`) and reads the Features list |
| `retroItem` | Retrospectives › one item | `{ project, itemKey }`; `RetroItemPanel` owns `retro`, `decide` and `point` in the address and gives the header, toolbar, board, rail and failure logs their parts |
| `retroInsights` | Retrospectives › Insights | `{ project }`; `RetroInsightsPanel` owns the view tabs and the range and gives `MergeThemes`, `RecurringThemes`, `KeepsWorking`, `ActionItemsTable` and `ChangesImpact` `{ project, insights }` |
| `sprintDemo` | Sprint Demo (after Retro) | `{ project, sprint, sprints }`; the slot mounts `SprintDemoPanel`, which reads the sprint's `SprintDemoDto` and gives the status band, player, chapters, features, script and YouTube notice `{ demo, player }`; it refetches on `sprintDemoChanged`, `agentSessionChanged` for the demo's item and `attachmentsChanged` |
| `sprintBacklog` | Sprint backlog | `{ project, sprint, sprints }` |
| `closeSprint` | Sprint header, every sprint tab | `{ project, sprint }`; shows the Close sprint button on a sprint that isn't closed and isn't in the future, and opens its dialog when pressed. Nothing opens by itself |
| `sprintGoalEdit` | rendered by `SprintHeader` | `{ project, sprint, sprints, onDone() }` |
| `settingsDraft` | Project settings (every tab; the frame) | `{ project, tab, states, integrations, demos, inspection: ReactNode }` |
| `settingsStates` | Project settings, inside `settingsDraft` | `{ project, tab }` |
| `settingsIntegrations` | Project settings, inside `settingsDraft` | `{ project, tab }` |
| `settingsDemos` | Project settings, inside `settingsDraft` (the Demos tab) | `{ project, tab }`; the slot mounts `SettingsDemos` with its own Save, never the draft's: Automatic demos and the environment text, the brand panel (logo and tokens) and the YouTube panel |
| `PromptsPage` | Ways of working (`WaysOfWorkingPage`, inside `ProjectScreen`) | `{ project }`: the built-in prompts by stage, their facts, and per-prompt custom versions saved outside any draft (admins edit, members read); the selected prompt is `?prompt=<key>` |
| `overview`, `leadtime`, `period`, `json` | Inspection (one, by `?view=`) | `{ project, view: InspectionMetricsViewDto, query: InspectionQuery, onQueryChange(patch) }` (`InspectionViewProps`); each is a view component under `features/inspectionMetrics/<view>/`, not a `slots/` file; `onQueryChange` writes the address, keeping `item` and replacing the history entry |
| `importStepper`, `importRun` | Jira import (both routes) | `{ project: ProjectDto \| null }` (null at `/import`) |
| `newProject` | New project | `{}` |
| `instanceGeneral`, `instanceUsers`, `instanceProjects` | Instance settings | `{ tab }` |
| `profileIdentity`, `profileAccount`, `profileConnectedAgents` | Your profile | `{}` |

`project` is a `ProjectDto`, `sprint` and `sprints` are `SprintDto` and `SprintDto[]`.

## Quick search

`features/quickSearch`. One dialog to jump to an item, sprint or project, or to run an action.

- **Opening it.** Press Ctrl+P (⌘P on macOS), click the search button next to the ShipLean mark, or, in the narrow strip (under 900px), the icon button after the project button. Pressing the shortcut while it is open puts the cursor back in the input and selects its text. The shortcut does nothing while another modal dialog is open. The browser's print dialog does not open.
- **Nothing typed.** The dialog shows Recent items, then the actions. Recent items are the work items you opened, kept in this browser's local storage for the signed-in person (the latest five are shown). If storage is blocked, the list is empty and nothing else breaks.
- **Results and keys.** Once you type, the dialog calls `GET /api/search` and groups the answer as Work items, Sprints and Projects, with the actions that match the text below. The open project's results come first in each group. ↑ ↓ move through the rows, ↵ opens the highlighted row and Esc closes the dialog. While a search runs the previous results stay, dimmed; a failed search shows an error with Retry, and the actions stay below it.
- **Where each result opens.**
  - An item opens in the item modal (`?item=KEY`) over the screen you are on. On a Backlogs page it opens in the modal too (Stories in every mode, Features, Epics), so Ctrl+P results there keep the list behind them. It opens its full item page instead for an item of another project, and on an install-level page (profile, instance settings, new project, import start, authorize). The rule is `features/itemPeek/opensInModal.ts`, shared with `ItemLink`.
  - A sprint opens its taskboard.
  - A project opens its backlog.
- **The actions.** Create epic, Create feature, Create story, Create bug and Create action item open the matching backlog with the new item row (for a feature, the New feature dialog) open and the type picked, through `?new=` (`newItemPath` in `routes.ts`). The stories backlog opens in list mode. Go to Backlogs, Go to Boards and Go to Sprints open that page of the open project; Go to Sprints is left out while the project's sprints are off. Toggle theme switches between light and dark and saves the choice to your profile; it is hidden until your account (`/api/me`) has loaded, because the saved theme is not known before then. The project actions are left out when no project is open. There is no Create task, nor a generic Create work item: a task is always created under a parent, so create it from its parent's item page.

## The project picker

The picker opens only from the project button in the side menu (tooltip "Switch project"). Ctrl/⌘+P opens quick search, not the picker, and opening quick search closes the picker. Picking a project in the top bar goes to the same screen in that project (`features/shell/sameScreenIn.ts`): the route id, its params and its query are kept, with the new key. Inspection keeps its view, range and split and drops the open sprint and task (a sprint's view goes to Lead time). Screens that belong to one project's sprint or item fall back: the sprint's pages go to All sprints (`sprints`), and a work item, its Feature board, timeline or demo goes to the Stories backlog. Sprint screens and task boards stand in for each other: from a sprint screen, a project without sprints opens its Task boards, and from Task boards or the No Feature board, a project with sprints opens All sprints. Retrospectives Search keeps its filters in the query, but switching project drops them (a theme or sprint of one project means nothing in another). An install-level page (profile, instance settings, new project, import start, authorize) or an unknown address also goes to the Stories backlog.

## Testing

Pure wiring is tested with vitest; component tests assert only each slot's `slot-<name>` root, never a slot's own content. Component tests mount `AppRoutes` with `hooksConfig.route` and stub `/api/**` (`pages/pagesFixtures.ts` has `stubProjectApi`). The scaffold roots and slot ids are `pagesTestIds` (`features/pages/testIds.ts`, twin `PagesTestIds.cs`). The acceptance page object is `Pages/Routes/ScaffoldScreen.cs`.
