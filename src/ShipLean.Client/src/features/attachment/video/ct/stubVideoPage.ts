import path from 'node:path';
import { fileURLToPath } from 'node:url';
import type { AttachmentVideoDto } from '@shiplean/core/api/attachments';
import { stubFeature } from '../../../feature/ct/stubFeature';

const fixture = path.resolve(
  path.dirname(fileURLToPath(import.meta.url)),
  '../../../../../../ShipLean.TestSupport/DemoFixtures/demo-fixture.mp4',
);

interface StubPage {
  route(url: string, handler: (route: StubRoute) => Promise<void>): Promise<unknown>;
}
interface StubRoute {
  request(): { method(): string; url(): string; postDataJSON(): unknown };
  fulfill(response: {
    status: number;
    contentType?: string;
    body?: string;
    path?: string;
  }): Promise<void>;
}

/**
 * What a video attachment page reads: the Markdown read says not_markdown, the video read answers `view` (or fails with
 * `videoError`), the bytes are the 8-second fixture unless `playable` is false, and plays are counted by `plays`. A file
 * that is not a video goes on to the HTML page's read, which says not_html.
 */
export async function stubVideoPage(
  page: StubPage,
  view: AttachmentVideoDto,
  options: {
    playable?: boolean;
    videoError?: { status: number; code: string; error: string };
    plays?: string[];
  } = {},
) {
  const stub = await stubFeature(page);
  stub.failNext('markdownView', 400, { error: 'Not a Markdown file.', code: 'not_markdown' });
  await page.route('**/api/attachments/*/video', (route) =>
    route.fulfill(
      options.videoError
        ? {
            status: options.videoError.status,
            contentType: 'application/json',
            body: JSON.stringify(options.videoError),
          }
        : { status: 200, contentType: 'application/json', body: JSON.stringify(view) },
    ),
  );
  await page.route('**/api/attachments/*/frame', (route) =>
    route.fulfill({
      status: 400,
      contentType: 'application/json',
      body: JSON.stringify({ code: 'not_html', error: 'That attachment is not an HTML page.' }),
    }),
  );
  await page.route('**/api/attachments/*/plays', (route) => {
    options.plays?.push(route.request().url());
    return route.fulfill({ status: 204 });
  });
  await page.route(`**${view.attachment.downloadUrl}`, (route) =>
    route.fulfill(
      options.playable === false
        ? { status: 415, contentType: 'text/plain', body: 'not a video' }
        : { status: 200, contentType: 'video/mp4', path: fixture },
    ),
  );
}
