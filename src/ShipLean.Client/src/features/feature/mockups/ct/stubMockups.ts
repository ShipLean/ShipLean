import type { FeatureMockupsDto, MockupScreenDto } from '@shiplean/core/api/design';

// The part of Playwright's Page and Route these stubs use (the CT package does not re-export the types).
interface StubRoute {
  fulfill(response: { status: number; contentType?: string; body?: string }): Promise<void>;
}
interface Page {
  route(url: string, handler: (route: StubRoute) => Promise<void>): Promise<unknown>;
}

const svg = (colour: string) =>
  `data:image/svg+xml,${encodeURIComponent(`<svg xmlns="http://www.w3.org/2000/svg" width="120" height="236"><rect width="120" height="236" fill="${colour}"/></svg>`)}`;

export const screen = (index: number, withDark = true): MockupScreenDto => ({
  name: `screen-${index}.png`,
  light: { id: `l${index}`, name: `screen-${index}.png`, url: svg('#eeeeee') },
  dark: withDark
    ? { id: `d${index}`, name: `screen-${index}.dark.png`, url: svg('#111111') }
    : null,
});

export const mockups = (screens: number, pages: number): FeatureMockupsDto => ({
  id: 'feature-100',
  key: 'SHIP-100',
  title: 'A Feature',
  state: { id: 's1', name: 'New', category: 'proposed' },
  label: 'proposed',
  pages: Array.from({ length: pages }, (_, i) => ({
    id: `p${i}`,
    name: `page-${i}.html`,
    sizeBytes: 100,
    design: false,
    openComments: 0,
    screenMockup: true,
    version: null,
    toAnswer: 0,
  })),
  screens: Array.from({ length: screens }, (_, i) => screen(i)),
  lastAddedLabel: '17 Dec',
  demo: null,
});

/** Answers the Feature's mock-ups read; `body` null answers design_disabled. Returns the number of reads. */
export async function stubMockups(page: Page, body: FeatureMockupsDto | null) {
  const calls = { reads: 0 };
  await page.route('**/api/projects/p1/design/mockups/SHIP-100', (route) => {
    calls.reads += 1;
    return route.fulfill(
      body
        ? { status: 200, contentType: 'application/json', body: JSON.stringify(body) }
        : {
            status: 403,
            contentType: 'application/json',
            body: JSON.stringify({ code: 'design_disabled', message: 'Design is off.' }),
          },
    );
  });
  return calls;
}
