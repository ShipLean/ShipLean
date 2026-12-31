import { expect } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../features/settings/testIds';
import { arrangeNewProject, fillNewProject, NEW_PROJECT_ROUTE } from './fixtures/newProject';
import { pageShots } from './shoot';

// The new project form at its "Plan in sprints" box (SHIP-810), which is below the fold: ticked and unticked.
// Regenerate with scripts/update-page-shots.sh newProject.

pageShots(
  [true, false].map((sprints) => ({
    name: sprints ? 'new-project-sprints' : 'new-project-sprintless',
    route: NEW_PROJECT_ROUTE,
    shell: false,
    arrange: arrangeNewProject,
    ready: (page) => expect(page.getByTestId(ids.newProjectForm)).toBeVisible(),
    act: (page) => fillNewProject(page, sprints),
  })),
);
