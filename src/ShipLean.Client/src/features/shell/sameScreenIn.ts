import {
  isInstanceLevel,
  routePath,
  type MatchedRoute,
  type RouteId,
  type RouteParams,
} from '../../routes';

// Where picking a project goes: the screen you are on, in that project (same route id, same query). A sprint's pages
// fall back to All sprints (the sprint is another project's), a meeting to the Meetings list, a ritual to the Rituals
// list, a mock-up viewer to Design › Mock-ups, a work item, its attachment, its Feature board, timeline or demo to the
// Stories backlog, and anything that is not a project screen (an install-level page, an unknown address) to the Stories
// backlog too. Sprint screens and the task boards stand in for each other: the one the picked project has is opened.
export function sameScreenIn(
  route: MatchedRoute | undefined,
  key: string,
  sprintsOn = true,
): string {
  if (route === undefined || isInstanceLevel(route.id)) return routePath('storiesBacklog', { key });
  switch (route.id) {
    case 'sprints':
    case 'sprintBacklog':
    case 'taskboard':
    case 'capacity':
    case 'sprintRetro':
    case 'sprintDemo':
      return routePath(sprintsOn ? 'sprints' : 'taskBoards', { key });
    case 'taskBoards':
    case 'noFeatureBoard':
      return routePath(sprintsOn ? 'sprints' : route.id, { key });
    case 'retros':
      // Its filters and the open retro name the old project's sprints, themes and retros.
      return routePath('retros', { key });
    case 'retroItem':
      // The item belongs to the old project; its Features list is the nearest screen.
      return routePath('retroFeatures', { key });
    case 'findings':
      // The installation is the old project's app's.
      return routePath('findings', { key });
    case 'meeting':
      // The meeting belongs to the old project; its list is the nearest screen.
      return routePath('meetings', { key });
    case 'ritual':
    case 'ritualEdit':
      // The ritual belongs to the old project; the Rituals list is the nearest screen.
      return routePath('rituals', { key });
    case 'designMockup':
      // The Feature belongs to the old project; the Mock-ups list is the nearest screen.
      return routePath('designMockups', { key });
    case 'inspectionMetrics':
      // The view, range and split carry over; the open sprint and task are the old project's, so a sprint's view goes
      // back to Lead time.
      return routePath(
        'inspectionMetrics',
        { key },
        {
          view: route.query.view === 'period' ? 'leadtime' : route.query.view,
          range: route.query.range,
          cut: route.query.cut,
        },
      );
    case 'workItem':
    case 'workItemAttachment':
    case 'featureBoard':
    case 'featureTimeline':
    case 'featureDemo':
      return routePath('storiesBacklog', { key });
    default:
      // The open item belongs to the old project, so it is dropped.
      return routePath(route.id, { ...route.params, key } as RouteParams[RouteId], {
        ...route.query,
        item: undefined,
      });
  }
}
