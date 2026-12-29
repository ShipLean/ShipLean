import { expect, test } from '@playwright/experimental-ct-react';
import fixture from '../../../../../ShipLean.TestSupport/DtoFixtures/attachments/attachments.json' with { type: 'json' };
import type { AttachmentDto, AttachmentYouTubeDto } from '@shiplean/core/api/attachments';
import { componentTestIds } from '../../../components/testIds';
import { mei, story } from '../ct/fixtures';
import { SideRailHarness } from '../ct/SideRailHarness';
import { stubApi } from '../ct/stubApi';
import { attachment, stubSide } from '../ct/stubSide';
import { featureTestIds } from '../../feature/testIds';
import { workItemTestIds as ids } from '../testIds';

const route = { hooksConfig: { route: '/p/SHIP/items/SHIP-141' } };

const video = (id: string, youtube: AttachmentYouTubeDto | null): AttachmentDto => ({
  ...attachment(id, `${id}.mp4`, mei),
  contentType: 'video/mp4',
  agentName: 'Claude Code',
  via: 'publish_video',
  youTube: youtube,
});

// The fixture has the API's own property names (AttachmentDtoTests pins them), so no hand-written stub can hide a misspelt one.
test('RailItem_WhenTheApiSendsAPublishedVideo_ShouldShowItsYouTubeLine', async ({
  mount,
  page,
}) => {
  const published = (fixture.attachments as unknown as AttachmentDto[]).filter(
    (item) => item.name === 'Saved card research findings.mp4',
  );
  await stubApi(page, story);
  await stubSide(page, mei, published, []);
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);

  await expect(screen.getByTestId(ids.attachmentYoutubeLink)).toHaveText(
    'Watch on YouTube (unlisted)',
  );
});

test('AttachmentYouTube_WhenPublished_ShouldLinkToTheVideoInANewTab', async ({ mount, page }) => {
  await stubApi(page, story);
  await stubSide(
    page,
    mei,
    [
      video('v1', {
        state: 'published',
        url: 'https://www.youtube.com/watch?v=abc123',
        privacy: 'unlisted',
        failure: null,
        warning: null,
        deletedLabel: null,
      }),
    ],
    [],
  );
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);

  const link = screen.getByTestId(ids.attachmentYoutubeLink);
  await expect(link).toHaveText('Watch on YouTube (unlisted)');
  await expect(link).toHaveAttribute('href', 'https://www.youtube.com/watch?v=abc123');
  await expect(link).toHaveAttribute('target', '_blank');
});

test('AttachmentYouTube_WhenPublishedWithAWarning_ShouldShowWhatDidNotStick', async ({
  mount,
  page,
}) => {
  await stubApi(page, story);
  await stubSide(
    page,
    mei,
    [
      video('v1', {
        state: 'published',
        url: 'https://www.youtube.com/watch?v=abc123',
        privacy: 'public',
        failure: null,
        warning: "YouTube didn't take the thumbnail, so it picked a frame.",
        deletedLabel: null,
      }),
    ],
    [],
  );
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);

  await expect(screen.getByTestId(ids.attachmentYoutubeLink)).toHaveText(
    'Watch on YouTube (public)',
  );
  await expect(screen.getByTestId(ids.attachmentYoutubeWarning)).toHaveText(
    "YouTube didn't take the thumbnail, so it picked a frame.",
  );
});

test('AttachmentYouTube_WhenSending_ShouldSaySo', async ({ mount, page }) => {
  await stubApi(page, story);
  await stubSide(
    page,
    mei,
    [
      video('v1', {
        state: 'pending',
        url: null,
        privacy: null,
        failure: null,
        warning: null,
        deletedLabel: null,
      }),
    ],
    [],
  );
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);

  await expect(screen.getByTestId(ids.attachmentYoutube)).toHaveText('Sending to YouTube');
  await expect(screen.getByTestId(ids.attachmentYoutubeRetry)).toHaveCount(0);
});

test('AttachmentYouTube_WhenFailedAndRetried_ShouldSayWhyThenSendItAgain', async ({
  mount,
  page,
}) => {
  await stubApi(page, story);
  const side = await stubSide(
    page,
    mei,
    [
      video('v1', {
        state: 'failed',
        url: null,
        privacy: null,
        failure: 'The upload limit for today is used up.',
        warning: null,
        deletedLabel: null,
      }),
    ],
    [],
  );
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);

  await expect(screen.getByTestId(ids.attachmentYoutube)).toContainText(
    'The upload limit for today is used up.',
  );
  await screen.getByTestId(ids.attachmentYoutubeRetry).click();

  await expect(screen.getByTestId(ids.attachmentYoutube)).toHaveAttribute('data-state', 'pending');
  expect(side.retried).toEqual(['v1']);
});

test('AttachmentYouTube_WhenFailedInTheSideRail_ShouldGiveTheReasonItsOwnLine', async ({
  mount,
  page,
}) => {
  const reason =
    'YouTube refused the upload because the daily limit for this channel is used up. Try again tomorrow.';
  await stubApi(page, story);
  await stubSide(
    page,
    mei,
    [
      video('v1', {
        state: 'failed',
        url: null,
        privacy: null,
        failure: reason,
        warning: null,
        deletedLabel: null,
      }),
    ],
    [],
  );
  // The item page's side column is 20rem wide.
  const screen = await mount(
    <div style={{ width: '20rem' }}>
      <SideRailHarness itemKey="SHIP-141" />
    </div>,
    route,
  );

  const line = screen.getByTestId(ids.attachmentYoutube);
  const text = line.getByTestId(ids.attachmentYoutubeFailure);
  await expect(text).toHaveText(reason);
  const container = (await line.boundingBox())!;
  const box = (await text.boundingBox())!;
  const chip = (await line.getByTestId(componentTestIds.chip).boundingBox())!;
  const retry = (await line.getByTestId(ids.attachmentYoutubeRetry).boundingBox())!;
  expect(box.width).toBeCloseTo(container.width, 0);
  expect(box.y).toBeGreaterThanOrEqual(chip.y + chip.height);
  expect(retry.y).toBeGreaterThanOrEqual(box.y + box.height);
});

test('AttachmentYouTube_WhenDeleted_ShouldSayWhenAndByWhomWithNoLinkOrRetry', async ({
  mount,
  page,
}) => {
  await stubApi(page, story);
  await stubSide(
    page,
    mei,
    [
      video('v1', {
        state: 'deleted',
        url: null,
        privacy: null,
        failure: null,
        warning: null,
        deletedLabel: 'today at 13:05 by Priya Nair',
      }),
    ],
    [],
  );
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);

  const line = screen.getByTestId(ids.attachmentYoutube);
  await expect(line).toHaveText('Deleted from YouTubetoday at 13:05 by Priya Nair');
  await expect(line.getByTestId(componentTestIds.chip)).toHaveText('Deleted from YouTube');
  await expect(line.getByTestId(componentTestIds.chip)).toHaveAttribute('data-tone', 'muted');
  await expect(screen.getByTestId(ids.attachmentYoutubeLink)).toHaveCount(0);
  await expect(screen.getByTestId(ids.attachmentYoutubeRetry)).toHaveCount(0);
});

test('AttachmentYouTube_WhenTheFileWasNotSentWithPublishVideo_ShouldShowNoLine', async ({
  mount,
  page,
}) => {
  await stubApi(page, story);
  await stubSide(page, mei, [attachment('a1', 'contract.pdf', mei)], []);
  const screen = await mount(<SideRailHarness itemKey="SHIP-141" />, route);

  await expect(screen.getByTestId(featureTestIds.railItem)).toHaveCount(1);
  await expect(screen.getByTestId(ids.attachmentYoutube)).toHaveCount(0);
});
