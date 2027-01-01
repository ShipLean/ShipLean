import { lazy, Suspense } from 'react';
import { Route, Routes } from 'react-router-dom';
import { AttachmentPage } from './pages/AttachmentPage';
import { MobileSignInPage } from './features/mobileSignIn/MobileSignInPage';
import { AuthorizePage } from './pages/AuthorizePage';
import { LoginPage } from './features/auth/LoginPage';
import { RootRedirect } from './features/auth/RootRedirect';
import { BacklogPage } from './pages/BacklogPage';
import { BoardPage } from './pages/BoardPage';
import { CapacityPage } from './pages/CapacityPage';
import { FeatureBoardPage } from './pages/FeatureBoardPage';
import { FeatureDemoPage } from './pages/FeatureDemoPage';
import { NoFeatureBoardPage } from './pages/NoFeatureBoardPage';
import { TaskBoardsPage } from './pages/TaskBoardsPage';
import { FeatureTimelinePage } from './pages/FeatureTimelinePage';
import { FindingsPage } from './pages/FindingsPage';
import { ImportPage } from './pages/ImportPage';
import { InspectionMetricsPage } from './pages/InspectionMetricsPage';
import { InstanceSettingsPage } from './pages/InstanceSettingsPage';
import { MeetingPage } from './pages/MeetingPage';
import { DesignMockupPage } from './pages/DesignMockupPage';
import { DesignOverviewPage } from './pages/DesignOverviewPage';
import { DesignTokensPage } from './pages/DesignTokensPage';
import { DesignMockupsPage } from './pages/DesignMockupsPage';
import { MeetingsPage } from './pages/MeetingsPage';
import { RitualEditPage } from './pages/RitualEditPage';
import { RitualNewPage } from './pages/RitualNewPage';
import { RitualPage } from './pages/RitualPage';
import { RitualsPage } from './pages/RitualsPage';
import { NewProjectPage } from './pages/NewProjectPage';
import { NotFoundPage } from './pages/NotFoundPage';
import { ProfilePage } from './pages/ProfilePage';
import { ProjectSettingsPage } from './pages/ProjectSettingsPage';
import { RetroFeaturesPage } from './pages/RetroFeaturesPage';
import { RetroInsightsPage } from './pages/RetroInsightsPage';
import { RetroItemPage } from './pages/RetroItemPage';
import { RetrosPage } from './pages/RetrosPage';
import { SprintBacklogPage } from './pages/SprintBacklogPage';
import { SprintRetroPage } from './pages/SprintRetroPage';
import { SprintDemoPage } from './pages/SprintDemoPage';
import { SprintsPage } from './pages/SprintsPage';
import { TaskboardPage } from './pages/TaskboardPage';
import { AgentRunPage } from './pages/AgentRunPage';
import { OldPromptsSettingsRedirect, WaysOfWorkingPage } from './pages/WaysOfWorkingPage';
import { WorkItemPage } from './pages/WorkItemPage';
import { oldPromptsSettingsPattern, routePattern } from './routes';
import { SprintScreensOnly } from './features/shell/SprintScreensOnly';
import { Shell } from './Shell';
import { ImageViewerHost } from './touch/imageViewer';

// The Changes page loads on its own: the diff renderer comes with it and only there.
const TaskChangesPage = lazy(() =>
  import('./pages/TaskChangesPage').then((m) => ({ default: m.TaskChangesPage })),
);

// The full route table, separate from main.tsx (which owns the router) so component tests can mount the exact routing
// the real app uses. Paths and ids are in routes.ts; docs/navigation.md lists the pages and their slots.
export function AppRoutes() {
  return (
    <>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path={routePattern('mobileSignIn')} element={<MobileSignInPage />} />
        <Route element={<Shell />}>
          <Route path={routePattern('newProject')} element={<NewProjectPage />} />
          <Route path={routePattern('instanceSettings')} element={<InstanceSettingsPage />} />
          <Route path={routePattern('profile')} element={<ProfilePage />} />
          <Route path={routePattern('importStart')} element={<ImportPage />} />
          <Route path={routePattern('authorize')} element={<AuthorizePage />} />
          <Route path={routePattern('storiesBacklog')} element={<BacklogPage level="stories" />} />
          <Route
            path={routePattern('featuresBacklog')}
            element={<BacklogPage level="features" />}
          />
          <Route path={routePattern('epicsBacklog')} element={<BacklogPage level="epics" />} />
          <Route path={routePattern('workItem')} element={<WorkItemPage />} />
          <Route path={routePattern('workItemAttachment')} element={<AttachmentPage />} />
          <Route path={routePattern('agentRun')} element={<AgentRunPage />} />
          <Route
            path={routePattern('taskChanges')}
            element={
              <Suspense fallback={null}>
                <TaskChangesPage />
              </Suspense>
            }
          />
          <Route path={routePattern('featureBoard')} element={<FeatureBoardPage />} />
          <Route path={routePattern('featureTimeline')} element={<FeatureTimelinePage />} />
          <Route path={routePattern('featureDemo')} element={<FeatureDemoPage />} />
          <Route path={routePattern('taskBoards')} element={<TaskBoardsPage />} />
          <Route path={routePattern('noFeatureBoard')} element={<NoFeatureBoardPage />} />
          <Route path={routePattern('storiesBoard')} element={<BoardPage level="stories" />} />
          <Route path={routePattern('featuresBoard')} element={<BoardPage level="features" />} />
          <Route path={routePattern('epicsBoard')} element={<BoardPage level="epics" />} />
          <Route element={<SprintScreensOnly />}>
            <Route path={routePattern('sprints')} element={<SprintsPage />} />
            <Route path={routePattern('sprintBacklog')} element={<SprintBacklogPage />} />
            <Route path={routePattern('taskboard')} element={<TaskboardPage />} />
            <Route path={routePattern('capacity')} element={<CapacityPage />} />
            <Route path={routePattern('sprintRetro')} element={<SprintRetroPage />} />
            <Route path={routePattern('sprintDemo')} element={<SprintDemoPage />} />
          </Route>
          <Route path={routePattern('retros')} element={<RetrosPage />} />
          <Route path={routePattern('retroFeatures')} element={<RetroFeaturesPage />} />
          <Route path={routePattern('retroItem')} element={<RetroItemPage />} />
          <Route path={routePattern('retroInsights')} element={<RetroInsightsPage />} />
          <Route path={routePattern('meetings')} element={<MeetingsPage />} />
          <Route path={routePattern('meeting')} element={<MeetingPage />} />
          <Route path={routePattern('rituals')} element={<RitualsPage />} />
          <Route path={routePattern('ritualNew')} element={<RitualNewPage />} />
          <Route path={routePattern('ritual')} element={<RitualPage />} />
          <Route path={routePattern('ritualEdit')} element={<RitualEditPage />} />
          <Route path={routePattern('designOverview')} element={<DesignOverviewPage />} />
          <Route path={routePattern('designTokens')} element={<DesignTokensPage />} />
          <Route path={routePattern('designMockups')} element={<DesignMockupsPage />} />
          <Route path={routePattern('designMockup')} element={<DesignMockupPage />} />
          <Route path={routePattern('inspectionMetrics')} element={<InspectionMetricsPage />} />
          <Route path={routePattern('findings')} element={<FindingsPage />} />
          <Route path={routePattern('waysOfWorking')} element={<WaysOfWorkingPage />} />
          <Route path={routePattern('jiraImport')} element={<ImportPage />} />
          <Route path={oldPromptsSettingsPattern} element={<OldPromptsSettingsRedirect />} />
          <Route path={routePattern('projectSettings')} element={<ProjectSettingsPage />} />
          <Route path={routePattern('projectSettingsIndex')} element={<ProjectSettingsPage />} />
          <Route path="/p/:key/*" element={<NotFoundPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
        <Route path="/" element={<RootRedirect />} />
      </Routes>
      <ImageViewerHost />
    </>
  );
}
