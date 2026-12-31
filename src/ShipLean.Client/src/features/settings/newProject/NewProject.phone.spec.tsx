import { expect, test } from '@playwright/experimental-ct-react';
import { AppRoutes } from '../../../AppRoutes';
import {
  arrangeNewProject,
  fillNewProject,
  NEW_PROJECT_ROUTE,
} from '../../../pages/screenshots/fixtures/newProject';
import { settingsTestIds as ids } from '../testIds';

for (const [name, sprints] of [
  ['Ticked', true],
  ['Unticked', false],
] as const) {
  test(`NewProject_WhenSprintsAre${name}OnAPhone_ShouldNotScrollSideways`, async ({
    mount,
    page,
  }) => {
    await arrangeNewProject(page);
    await mount(<AppRoutes />, {
      hooksConfig: { fullWindow: true, route: NEW_PROJECT_ROUTE },
    });
    await fillNewProject(page, sprints);

    // Against the phone's own width: a mobile window grows to fit what overflows it.
    expect(page.viewportSize()?.width, 'phone specs run only in the CT phone project').toBe(390);
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth),
      'the document',
    ).toBeLessThanOrEqual(390);
    const rightmost = await page
      .getByTestId(ids.newProjectForm)
      .evaluate((form) =>
        Math.max(
          ...[form, ...form.querySelectorAll('*')].map(
            (element) => element.getBoundingClientRect().right,
          ),
        ),
      );
    expect(rightmost, 'the form').toBeLessThanOrEqual(390);
  });
}
