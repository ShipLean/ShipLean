import none from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-none.json' with { type: 'json' };
import ready from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready.json' with { type: 'json' };
import unlisted from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-unlisted.json' with { type: 'json' };
import analyticsUnreachable from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-ready-analytics-unreachable.json' with { type: 'json' };
import privateDemo from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-private.json' with { type: 'json' };
import youtubeFailed from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-youtube-failed.json' with { type: 'json' };
import working from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/sprint-demo-working.json' with { type: 'json' };
import settingsDefault from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/project-demo-settings.json' with { type: 'json' };
import settingsBranded from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/project-demo-settings-branded.json' with { type: 'json' };
import demoAssets from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/demo-assets.json' with { type: 'json' };
import type {
  DemoAssetsDto,
  ProjectDemoSettingsDto,
  SprintDemoDto,
  YouTubeProjectDto,
} from '@shiplean/core/api/demos';
import type { SprintDto } from '@shiplean/core/api/sprints';
import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { expect } from '@playwright/experimental-ct-react';
import { demosTestIds } from '../../../features/demos/testIds';
import { attachment, change, revision } from '../../../features/workItem/ct/stubSide';
import { stubAssetFiles } from '../../../features/settings/demos/assets/ct/assetFiles';
import { assets as assetList } from '../../../features/settings/demos/assets/ct/assetsData';
import { PEOPLE } from '../shellStub';
import { sprintsWithGoals } from './sprints';
import type { Page } from '../shoot';
import { actionItem } from './workItem';

// The Demo tab and the Demos settings as the K4 and K6 rules allow them (demos.test.ts beside this file holds each
// state to those rules). The pinned JSON in TestSupport/DtoFixtures/demos is the base; a state the pins don't cover is
// derived from the nearest pin, changing only what its status changes.

/** The ended sprint the mockup draws (design/screens/sprint-demo.html): Sprint 23. */
export const ENDED_SPRINT = 'sprint-23';
/** The sprint that is still running, for Closable. */
export const OPEN_SPRINT = 'sprint-24';

const asDemo = (pin: unknown): SprintDemoDto => pin as SprintDemoDto;

const forSprint = (demo: SprintDemoDto, id: string, name: string): SprintDemoDto => ({
  ...demo,
  sprintId: id,
  sprintName: name,
});

// The pins are written for Sprint 24; the script and the BAU item's title name the sprint, so they move with it.
const ended = (demo: SprintDemoDto): SprintDemoDto => ({
  ...forSprint(demo, ENDED_SPRINT, 'Sprint 23'),
  scriptHtml: demo.scriptHtml?.replaceAll('Sprint 24', 'Sprint 23') ?? null,
  run:
    demo.run === null
      ? null
      : { ...demo.run, itemTitle: demo.run.itemTitle.replaceAll('Sprint 24', 'Sprint 23') },
});

const noneDemo = ended(asDemo(none));
const readyDemo = ended(asDemo(ready));
const workingDemo = ended(asDemo(working));
const workingRun = workingDemo.run!;

/** Sprints 21 to 23 closed and decided, Sprint 24 running: the shell the Demo tab is shot in. */
export const demoSprints: SprintDto[] = sprintsWithGoals.map((sprint) =>
  sprint.status === 'past' ? { ...sprint, rolloverStatus: 'decided' } : sprint,
);

export const demoStates = {
  /** Sprint 24 is still open and has no demo: nothing to create yet. */
  closable: {
    ...forSprint(asDemo(none), OPEN_SPRINT, 'Sprint 24'),
    status: 'closable',
    statusMessage: 'Close the sprint to make its demo.',
    actions: {
      canCreate: false,
      createBlockedMessage: null,
      createWarning: null,
      canRetryYouTube: false,
    },
  },
  none: noneDemo,
  /** The automatic demo could not start: no BAU item was made, so no run. */
  blocked: {
    ...noneDemo,
    status: 'blocked',
    statusMessage: "The automatic demo didn't start: Storefront has no agent connection.",
    actions: {
      canCreate: false,
      createBlockedMessage: 'Connect an agent to this project, then create the demo here.',
      createWarning: null,
      canRetryYouTube: false,
    },
  },
  /** Asked for, and no session has started yet. */
  requested: {
    ...workingDemo,
    status: 'requested',
    run: { ...workingRun, sessionState: null },
    actions: {
      canCreate: true,
      createBlockedMessage: null,
      createWarning: null,
      canRetryYouTube: false,
    },
  },
  working: workingDemo,
  /** The upload link expired with nothing delivered: the session has ended. */
  failed: {
    ...workingDemo,
    status: 'failed',
    statusMessage: 'The upload link expired before a video came back.',
    run: { ...workingRun, sessionState: 'ended' },
    actions: {
      canCreate: true,
      createBlockedMessage: null,
      createWarning: null,
      canRetryYouTube: false,
    },
  },
  ready: readyDemo,
  readyAnalyticsUnreachable: ended(asDemo(analyticsUnreachable)),
  youtubeUnlisted: ended(asDemo(unlisted)),
  youtubePrivate: ended(asDemo(privateDemo)),
  youtubeFailed: ended(asDemo(youtubeFailed)),
} satisfies Record<string, SprintDemoDto>;

export async function stubDemo(page: Page, demo: SprintDemoDto) {
  await page.route('**/api/sprints/*/demo', (route) => route.fulfill({ json: demo }));
  // No video file is served: the element settles on its error state with its controls (an empty 200 leaves the
  // browser's loading spinner turning). A shot of the player waits for videoSettled, which waits out the spinner.
  await page.route('**/api/attachments/*/content', (route) => route.fulfill({ status: 404 }));
  // The nocookie embed is a third-party page: a plain dark frame stands in for it.
  await page.route('https://www.youtube-nocookie.com/**', (route) =>
    route.fulfill({
      contentType: 'text/html',
      body: '<html><body style="margin:0;background:#101418"></body></html>',
    }),
  );
}

/** The pseudo of the loading panel inside Chromium's own <video> controls. It stays once the video is settled; the
 * spinner inside it (any element under it) is removed when the spinner is down. */
const LOADING_PANEL = '-internal-media-controls-loading-panel';

interface DomNode {
  nodeType: number;
  attributes?: string[];
  children?: DomNode[];
  shadowRoots?: DomNode[];
}

const inside = (node: DomNode) => [...(node.children ?? []), ...(node.shadowRoots ?? [])];

const findPanel = (node: DomNode): DomNode | null => {
  const at = node.attributes?.indexOf('pseudo') ?? -1;
  if (at >= 0 && node.attributes![at + 1] === LOADING_PANEL) return node;
  for (const child of inside(node)) {
    const panel = findPanel(child);
    if (panel !== null) return panel;
  }
  return null;
};

const ELEMENT_NODE = 1;
const hasElements = (node: DomNode): boolean =>
  inside(node).some((child) => child.nodeType === ELEMENT_NODE || hasElements(child));

/**
 * Waits until the demo <video> has settled on its error state (stubDemo answers its file with a 404) and the browser
 * has taken its loading spinner down. The spinner does not stop when the error lands: Chromium lets it finish its turn
 * (up to about 1.5s) before removing it, and it lives in the browser's own shadow DOM, which no locator or page script
 * reaches, so the check reads the DOM through DevTools. Without it a shot catches the spinner at a different angle, or
 * not at all, from run to run (SHIP-1871, SHIP-1926). The panel must be found: if a browser update renames it, the
 * wait times out instead of passing with the spinner still turning.
 */
export async function videoSettled(page: Page) {
  const video = page.getByTestId(demosTestIds.demoVideo);
  // NETWORK_NO_SOURCE: the 404 has landed, so no new loading spinner can start.
  await expect(video).toHaveJSProperty('networkState', 3);
  const devTools = await page.context().newCDPSession(page);
  try {
    await expect
      .poll(async () => {
        const { root } = await devTools.send('DOM.getDocument', { depth: -1, pierce: true });
        const panel = findPanel(root as DomNode);
        if (panel === null) return 'no loading panel';
        return hasElements(panel) ? 'spinner turning' : 'spinner down';
      })
      .toBe('spinner down');
  } finally {
    await devTools.detach();
  }
}

// ---- Demos settings (design/screens/settings-demos*.png) ----

const asSettings = (pin: unknown): ProjectDemoSettingsDto => pin as ProjectDemoSettingsDto;

const withYouTube = (youTube: YouTubeProjectDto): ProjectDemoSettingsDto => ({
  ...asSettings(settingsDefault),
  youTube,
});

const channel: YouTubeProjectDto = {
  status: 'pending',
  channelTitle: 'Storefront Official',
  visibility: null,
  checkedLabel: null,
  refusal: null,
};

export const settingsStates = {
  /** No YouTube client on the instance, ShipLean's own logo and tokens. */
  off: asSettings(settingsDefault),
  /** The project's own logo and tokens, and a connected channel. */
  branded: asSettings(settingsBranded),
  /** Eight assets, every kind but Other (demo-assets.json), one with a very long name. */
  withAssets: { ...asSettings(settingsDefault), assets: demoAssets as DemoAssetsDto },
  notConnected: withYouTube({ ...channel, status: 'notConnected', channelTitle: null }),
  pending: withYouTube(channel),
  refused: withYouTube({
    ...channel,
    refusal:
      "YouTube gave the test video private visibility, not the unlisted you chose. The channel or its account settings decide this. Change the channel's setting and check again, choose private, or don't use YouTube.",
  }),
} satisfies Record<string, ProjectDemoSettingsDto>;

export async function stubDemoSettings(page: Page, settings: ProjectDemoSettingsDto) {
  await page.route('**/api/projects/*/demo-settings', (route) => route.fulfill({ json: settings }));
  await page.route('**/api/projects/*/demo-brand/logo?*', (route) =>
    route.fulfill({
      contentType: 'image/svg+xml',
      body: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 32" width="640" height="128"><rect width="160" height="32" rx="6" fill="#c2410c"/><text x="80" y="21" text-anchor="middle" font-size="14" font-family="sans-serif" fill="#fff">Acme</text></svg>',
    }),
  );
}

/** The lengths the mock-up draws for the two tracks and the clip, in seconds. */
const TRACK_SECONDS = [209, 200, 14];

/** Answers every asset file with a generated sound of a fixed length or a small picture, so each run draws the same. */
export async function stubAssetContent(page: Page) {
  const [bed, cinematic] = assetList.assets.filter((asset) => asset.preview === 'audio');
  const clip = assetList.assets.find((asset) => asset.preview === 'video')!;
  await stubAssetFiles(page, {
    secondsByUrl: {
      [`${bed.id}/content`]: TRACK_SECONDS[0],
      [`${cinematic.id}/content`]: TRACK_SECONDS[1],
      [`${clip.id}/content`]: TRACK_SECONDS[2],
    },
  });
}

/** The pinned page header's height plus a gap, in px. */
const PINNED_HEADER = { desktop: 66, phone: 60 };

/** Brings the panel into view and waits for every row, every track's length and every picture. */
export async function assetsSettled(page: Page) {
  const panel = page.getByTestId(demosTestIds.demoAssetsPanel);
  await expect(page.getByTestId(demosTestIds.demoAssetRow)).toHaveCount(assetList.assets.length);
  const plays = page.getByTestId(demosTestIds.demoAssetPlay);
  await expect(plays).toHaveCount(3);
  for (const play of await plays.all()) await expect(play).toContainText(/\d+:\d\d/);
  // `complete` is also true for a picture that failed to load, so the stubbed picture's own width is awaited.
  const pictures = panel.locator('img');
  await expect(pictures).toHaveCount(3);
  for (const picture of await pictures.all()) {
    await expect(picture).toHaveJSProperty('naturalWidth', 160);
  }
  // The panel is taller than the window's free part: its top goes just under the page's pinned header, so the title
  // and Add asset button show.
  await panel.evaluate(
    (el, pinned) => {
      let scroller = el.parentElement;
      while (scroller !== null && scroller.scrollHeight <= scroller.clientHeight) {
        scroller = scroller.parentElement;
      }
      if (scroller === null) throw new Error('Nothing around the Assets panel scrolls.');
      scroller.scrollTop +=
        el.getBoundingClientRect().top - scroller.getBoundingClientRect().top - pinned;
    },
    (page.viewportSize()?.width ?? 0) <= 390 ? PINNED_HEADER.phone : PINNED_HEADER.desktop,
  );
  await expect(panel).toBeInViewport();
}

/** Opens the Add dialog and chooses the mock-up's file; the name and kind are guessed from it, the note is typed. */
export async function openAddDialog(page: Page) {
  await page.getByTestId(demosTestIds.demoAssetsAdd).click();
  await expect(page.getByTestId(demosTestIds.demoAssetDialog)).toBeVisible();
  await page.getByTestId(demosTestIds.demoAssetFile).setInputFiles({
    name: 'cinematic-build.mp3',
    mimeType: 'audio/mpeg',
    buffer: Buffer.alloc(4404019),
  });
  await page.getByTestId(demosTestIds.demoAssetWhen).fill(assetList.assets[1].whenToUse!);
  await expect(page.getByTestId(demosTestIds.demoAssetName)).toHaveValue('Cinematic build');
  await expect(page.getByTestId(demosTestIds.demoAssetKind)).toHaveValue('music');
  await settleDialog(page);
}

/** Opens the Edit dialog of the first asset (the explainer bed). */
export async function openEditDialog(page: Page) {
  await page.getByTestId(demosTestIds.demoAssetEdit).first().click();
  await expect(page.getByTestId(demosTestIds.demoAssetDialog)).toBeVisible();
  await expect(page.getByTestId(demosTestIds.demoAssetName)).toHaveValue(assetList.assets[0].name);
  await settleDialog(page);
}

// No field keeps the focus ring in the shot.
const settleDialog = (page: Page) =>
  page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());

// ---- The BAU item the demo runs as ----

/** SHIP-200, the BAU item `working` and `ready` point at: Business As Usual, on no sprint, board or parent. */
export const bauItem: WorkItemDto = {
  ...actionItem,
  id: 'w200',
  key: 'SHIP-200',
  number: 200,
  type: { id: 'bau', name: 'BAU' },
  title: 'Sprint 23 demo',
  description:
    'Make the demo video for Sprint 23: walk through what the sprint finished and upload it from the link in the session.',
  descriptionHtml:
    '<p>Make the demo video for Sprint 23: walk through what the sprint finished and upload it from the link in the session.</p>',
  state: { id: 's-bau-active', name: 'Active', category: 'inProgress' },
  assignee: null,
  createdBy: PEOPLE.priya,
  changedBy: PEOPLE.priya,
  priority: 3,
  points: null,
  createdAtLabel: 'Mon 2 Nov',
  changedAtLabel: 'Mon 2 Nov, 10:15',
};

/** What the agent uploaded to SHIP-200: the video, its chapters and its script. */
export const bauAttachments = [
  {
    ...attachment('a1', 'sprint-demo.mp4', PEOPLE.priya, 50841),
    workItemId: 'w200',
    createdLabel: 'Mon 2 Nov',
  },
  {
    ...attachment('a2', 'sprint-demo-chapters.json', PEOPLE.priya, 412),
    workItemId: 'w200',
    createdLabel: 'Mon 2 Nov',
  },
  {
    ...attachment('a3', 'sprint-demo-script.md', PEOPLE.priya, 1820),
    workItemId: 'w200',
    createdLabel: 'Mon 2 Nov',
  },
];

export const bauRevisions = [
  revision(2, PEOPLE.priya, [change('state', 's-bau-new', 's-bau-active', ['New', 'Active'])], {
    changedAtLabel: 'Mon 2 Nov, 10:15',
  }),
];
