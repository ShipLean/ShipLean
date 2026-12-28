import { expect, test } from '@playwright/experimental-ct-react';
import { ritualsTestIds as ids } from '../testIds';
import { harnessIds } from '../parts/ct/harnessIds';
import { RitualsStatesHarness } from '../parts/ct/RitualsStatesHarness';

// The note of a project whose agent connection was removed at 1000 px (design/screens/rituals-blocked.light.png), in light and
// dark. The table under it is RitualsList's. The phone is RitualsBlocked.phone.spec.tsx.
const sentence =
  'This project has no agent connection. Runs that come due are listed as blocked, and nothing is deleted.';

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsBlocked_WhenAdmin_ShouldSayWhyAndOfferToChooseAConnection_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1000, height: 700 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(<RitualsStatesHarness which="blocked" canManage />, {
      hooksConfig: { route: '/p/SHIP/rituals' },
    });

    await expect(page.getByTestId(ids.blocked)).toContainText(`Rituals can’t start. ${sentence}`);
    await expect(page.getByTestId(ids.blockedAction)).toHaveText('Choose a connection');
    // No margin of its own: the note fills the width it is given (a mount is 248px narrower than the window).
    const note = (await page.getByTestId(ids.blocked).boundingBox())!;
    expect(note.x).toBe(0);
    expect(note.width).toBe(1000 - 248);
  });
}

test('RitualsBlocked_WhenAdminChoosesAConnection_ShouldOpenSettingsGeneral', async ({
  mount,
  page,
}) => {
  await page.setViewportSize({ width: 1000, height: 700 });
  await mount(<RitualsStatesHarness which="blocked" canManage />, {
    hooksConfig: { route: '/p/SHIP/rituals' },
  });

  await page.getByTestId(ids.blockedAction).click();

  await expect(page.getByTestId(harnessIds.location)).toHaveText('/p/SHIP/settings/general');
});

for (const scheme of ['light', 'dark'] as const) {
  test(`RitualsBlocked_WhenMember_ShouldSayWhyWithoutTheAction_${scheme}`, async ({
    mount,
    page,
  }) => {
    await page.setViewportSize({ width: 1000, height: 700 });
    await page.emulateMedia({ colorScheme: scheme });
    await mount(<RitualsStatesHarness which="blocked" canManage={false} />, {
      hooksConfig: { route: '/p/SHIP/rituals' },
    });

    await expect(page.getByTestId(ids.blocked)).toContainText(sentence);
    await expect(page.getByTestId(ids.blockedAction)).toHaveCount(0);
  });
}
