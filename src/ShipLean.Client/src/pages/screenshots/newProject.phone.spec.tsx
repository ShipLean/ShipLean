import { expect } from '@playwright/experimental-ct-react';
import { settingsTestIds as ids } from '../../features/settings/testIds';
import { arrangeNewProject, fillNewProject, NEW_PROJECT_ROUTE } from './fixtures/newProject';
import { phonePageShots } from './shootPhone';

// The new project form on a phone, at its "Plan in sprints" box and the first sprint's dates. Regenerate with
// scripts/update-page-shots.sh src/pages/screenshots/newProject.phone.spec.tsx.

phonePageShots([
  {
    name: 'new-project-sprints',
    route: NEW_PROJECT_ROUTE,
    shell: false,
    arrange: arrangeNewProject,
    ready: (page) => expect(page.getByTestId(ids.newProjectForm)).toBeVisible(),
    act: (page) => fillNewProject(page, true),
  },
]);
