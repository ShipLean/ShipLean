import { attachments } from './feature';
import type {
  DesignMockupFeatureDto,
  DesignMockupsDto,
  FeatureMockupsDto,
  MockupLabel,
  MockupScreenDto,
} from '@shiplean/core/api/design';

// Design › Mock-ups fixtures for the page shots (design/screens/design.html, ?view=mockups and ?view=mock): a few Features
// across the four labels, each with pictures drawn as small phone-shaped SVGs so the baselines need no image files.

const picture = (fill: string, ink: string, width: number, height: number) =>
  `data:image/svg+xml,${encodeURIComponent(
    `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}"><rect width="${width}" height="${height}" fill="${fill}"/><rect x="12" y="14" width="${width - 24}" height="10" rx="3" fill="${ink}" opacity="0.5"/><rect x="12" y="34" width="${(width - 24) / 2}" height="8" rx="3" fill="${ink}" opacity="0.3"/><rect x="12" y="${height - 34}" width="${width - 24}" height="20" rx="5" fill="${ink}" opacity="0.7"/></svg>`,
  )}`;

const screenFor = (index: number, width: number, height: number): MockupScreenDto => ({
  name: `screen-${index}.png`,
  light: {
    id: `l${index}-${width}`,
    name: `screen-${index}.png`,
    url: picture('#faf7f2', '#8a3a1c', width, height),
  },
  dark: {
    id: `d${index}-${width}`,
    name: `screen-${index}.dark.png`,
    url: picture('#151210', '#e08a5c', width, height),
  },
});

const screens = (count: number, width = 110, height = 220) =>
  Array.from({ length: count }, (_, index) => screenFor(index, width, height));

const states: Record<MockupLabel, { id: string; name: string; category: string }> = {
  proposed: { id: 's-new', name: 'New', category: 'proposed' },
  inProgress: { id: 's-active', name: 'Active', category: 'inProgress' },
  shipped: { id: 's-done', name: 'Done', category: 'completed' },
  dropped: { id: 's-removed', name: 'Removed', category: 'removed' },
};

const feature = (
  key: string,
  title: string,
  label: MockupLabel,
  screenCount: number,
  lastAddedLabel: string,
  width?: number,
  height?: number,
): DesignMockupFeatureDto => ({
  id: `f-${key}`,
  key,
  title,
  state: states[label] as DesignMockupFeatureDto['state'],
  label,
  screenCount,
  pageCount: 1,
  designCount: 0,
  designs: null,
  lastAddedLabel,
  demo: null,
  // The server sends the first eight; the row's +N counts the rest.
  screens: screens(Math.min(screenCount, 8), width, height),
});

export const mockupFeatures: DesignMockupFeatureDto[] = [
  feature('SHIP-1132', 'First-run setup wizard and grouped Settings', 'proposed', 19, 'Thu 10 Dec'),
  feature(
    'SHIP-1128',
    'Several recording languages, chosen at record time',
    'proposed',
    16,
    'Wed 9 Dec',
  ),
  feature(
    'SHIP-1133',
    'Design review: denser layout, tap feedback',
    'inProgress',
    30,
    'Thu 10 Dec',
  ),
  feature('SHIP-562', 'Watch remote for a running recording', 'shipped', 22, 'Mon 7 Dec', 120, 120),
  feature(
    'SHIP-6',
    'Choose the LLM: OpenRouter or a local model',
    'shipped',
    13,
    'Tue 8 Dec',
    170,
    110,
  ),
  feature(
    'SHIP-14',
    'Your own voice profile, used on the phone and the server',
    'dropped',
    18,
    'Sun 6 Dec',
  ),
];

export const mockupsList: DesignMockupsDto = {
  features: mockupFeatures,
  counts: { all: 20, proposed: 2, inProgress: 1, shipped: 16, dropped: 1 },
};

export const mockupViewerFeature: FeatureMockupsDto = {
  id: 'f-SHIP-1132',
  key: 'SHIP-1132',
  title: 'First-run setup wizard and grouped Settings',
  state: states.proposed as FeatureMockupsDto['state'],
  label: 'proposed',
  pages: [
    {
      id: 'p-setup',
      name: 'setup-wizard.html',
      sizeBytes: 412_000,
      design: false,
      openComments: 0,
      screenMockup: true,
      version: null,
      toAnswer: 0,
    },
  ],
  screens: screens(6, 195, 390),
  lastAddedLabel: 'Thu 10 Dec',
  demo: null,
};

/** The same mock-up once its Feature is finished, which is when a Feature demo can be made. */
export const shippedViewerFeature: FeatureMockupsDto = {
  ...mockupViewerFeature,
  state: states.shipped as FeatureMockupsDto['state'],
  label: 'shipped',
};

export const mockupFrameBase = '/api/mockups/tok/';

export const mockupPageHtml = `<!doctype html><html><body style="margin:0;font:14px system-ui;background:#faf7f2;color:#2a2018">
<main style="max-width:420px;margin:48px auto;padding:24px;background:#fff;border:1px solid #e4dccf;border-radius:12px">
<h1 data-testid="mock-ready" style="margin:0 0 8px;font-size:20px">Welcome, Priya</h1>
<p style="color:#6b5d50">Record on this phone or a voice recorder. We keep the transcript here.</p>
<button style="margin-top:16px;padding:10px 18px;background:#b8452a;color:#fff;border:0;border-radius:8px">Set up</button>
</main></body></html>`;

/** SHIP-100's attachments with its picture and a page marked as screen mock-ups, for the Feature page shots. */
export const markedAttachments = [
  ...attachments.map((a) => (a.name === 'checkout-flow.svg' ? { ...a, screenMockup: true } : a)),
  {
    ...attachments[3]!,
    id: 'a-wizard',
    name: 'setup-wizard.html',
    contentType: 'text/html',
    kind: 'file' as const,
    screenMockup: true,
  },
];
