import type { RouteId } from '../../../routes';

// Which route ids belong to which side-menu section, so the section stays lit on its sub-pages.
export const backlogsRoutes: readonly RouteId[] = [
  'storiesBacklog',
  'featuresBacklog',
  'epicsBacklog',
  'workItem',
  'workItemAttachment',
  'featureBoard',
  'featureTimeline',
  'featureDemo',
];
export const boardsRoutes: readonly RouteId[] = ['storiesBoard', 'featuresBoard', 'epicsBoard'];
export const sprintsRoutes: readonly RouteId[] = [
  'sprints',
  'sprintBacklog',
  'taskboard',
  'capacity',
  'sprintRetro',
  'sprintDemo',
];
export const retrosRoutes: readonly RouteId[] = [
  'retros',
  'retroFeatures',
  'retroItem',
  'retroInsights',
];
export const inspectionRoutes: readonly RouteId[] = ['inspectionMetrics'];
export const designRoutes: readonly RouteId[] = [
  'designOverview',
  'designTokens',
  'designMockups',
  'designMockup',
];
export const meetingsRoutes: readonly RouteId[] = ['meetings', 'meeting'];
export const ritualsRoutes: readonly RouteId[] = ['rituals', 'ritualNew', 'ritual', 'ritualEdit'];
