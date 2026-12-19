import { expect, test } from '@playwright/experimental-ct-react';
import type { AttachmentDto } from '@shiplean/core/api/attachments';
import { priya } from '../../workItem/ct/fixtures';
import { stubApi } from '../../workItem/ct/stubApi';
import { stubComments } from '../../workItem/ct/stubDetails';
import { attachment, stubSide } from '../../workItem/ct/stubSide';
import { WorkItemFormHarness } from '../../workItem/ct/WorkItemFormHarness';
import { designReviewTestIds as dr } from '../../designReview/testIds';
import { mockups, stubMockups } from '../mockups/ct/stubMockups';
import { stubDesignOn } from '../ct/stubDesign';
import { feature, stubFeature } from '../ct/stubFeature';
import { featureTestIds as ids } from '../testIds';

type StubbedPage = Parameters<typeof stubApi>[0] &
  Parameters<typeof stubSide>[0] &
  Parameters<typeof stubComments>[0] &
  Parameters<typeof stubFeature>[0] &
  Parameters<typeof stubDesignOn>[0];

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-100' } };

const page = (id: string, name: string, over: Partial<AttachmentDto> = {}): AttachmentDto => ({
  ...attachment(id, name, priya, 96000),
  contentType: 'text/html',
  kind: 'file',
  ...over,
});

const json = (body: unknown) => ({
  status: 200,
  contentType: 'application/json',
  body: JSON.stringify(body),
});

async function stubAll(p: StubbedPage, initial: AttachmentDto[], reviewOn: boolean) {
  let list = initial;
  const posted: { id: string; design: boolean }[] = [];
  await stubApi(p, feature);
  await stubSide(p, priya, initial, []);
  await stubComments(p, priya, []);
  await stubFeature(p);
  await stubDesignOn(p, true, reviewOn);
  await stubMockups(p, mockups(0, 0));
  await p.route('**/api/work-items/*/attachments', (r) => r.fulfill(json(list)));
  await p.route('**/api/attachments/*/design', (r) => {
    const id = new URL(r.request().url()).pathname.split('/').slice(-2)[0] as string;
    const { design } = r.request().postDataJSON() as { design: boolean };
    posted.push({ id, design });
    list = list.map((a) => (a.id === id ? { ...a, design } : a));
    return r.fulfill(json(list.find((a) => a.id === id)));
  });
  return { posted };
}

test('RailItem_WhenDesignReviewOff_ShouldShowNoDesignMark', async ({ mount, page: p }) => {
  await stubAll(p, [page('h1', 'setup-choices.html', { design: true, screenMockup: true })], false);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.railItemMockupToggle)).toHaveCount(1);
  await expect(screen.getByTestId(dr.railDesignToggle)).toHaveCount(0);
  await expect(screen.getByTestId(dr.railDesignMark)).toHaveCount(0);
  await expect(screen.getByTestId(ids.railGroupDesign)).toHaveCount(0);
  await expect(screen.getByText('Designs to review')).toHaveCount(0);
});

test('RailItem_WhenTheToggleIsPressed_ShouldPostTheMark', async ({ mount, page: p }) => {
  const { posted } = await stubAll(p, [page('h1', 'setup-choices.html')], true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  const toggle = screen.getByTestId(dr.railDesignToggle);
  await expect(toggle).toHaveAttribute('aria-pressed', 'false');
  await toggle.click();

  await expect(screen.getByTestId(ids.railGroupDesign).getByTestId(dr.railDesignMark)).toHaveCount(
    1,
  );
  expect(posted).toEqual([{ id: 'h1', design: true }]);
});

test('RailItem_WhenADesign_ShouldOpenTheReviewPage', async ({ mount, page: p }) => {
  await stubAll(p, [page('h1', 'setup-choices.html', { design: true })], true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  const open = screen.getByTestId(ids.railGroupDesign).getByTestId(ids.railItemOpen);
  await expect(open).toHaveAttribute(
    'href',
    '/p/SHIP/design/mockups/SHIP-100?file=setup-choices.html',
  );
});

test('Rail_WhenAPageIsBothAScreenMockupAndADesign_ShouldListItOnceUnderDesigns', async ({
  mount,
  page: p,
}) => {
  await stubAll(p, [page('h1', 'both.html', { design: true, screenMockup: true })], true);
  const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

  await expect(screen.getByTestId(ids.railGroupDesign).getByTestId(ids.railItemOpen)).toHaveCount(
    1,
  );
  await expect(screen.getByTestId(ids.attachmentsRail).getByTestId(ids.railItemOpen)).toHaveCount(
    1,
  );
  await expect(
    screen.getByTestId(ids.railGroupDesign).getByTestId(ids.railItemMockupToggle),
  ).toHaveAttribute('aria-pressed', 'true');
});

test.describe('on a phone', () => {
  test.use({ viewport: { width: 390, height: 844 } });

  test('RailItem_WhenPhone_ShouldKeepTheToggleReachable', async ({ mount, page: p }) => {
    await stubAll(p, [page('h1', 'setup-choices.html', { design: true })], true);
    const screen = await mount(<WorkItemFormHarness itemKey="SHIP-100" />, route);

    const box = await screen.getByTestId(dr.railDesignToggle).boundingBox();
    expect(box!.x + box!.width).toBeLessThanOrEqual(390);
    expect(box!.width).toBeGreaterThanOrEqual(40);
  });
});
