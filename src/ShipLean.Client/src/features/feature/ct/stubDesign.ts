// The part of Playwright's Page and Route these stubs use (the CT package does not re-export the types).
interface StubRoute {
  fulfill(response: { status: number; contentType?: string; body?: string }): Promise<void>;
}
interface Page {
  route(url: string, handler: (route: StubRoute) => Promise<void>): Promise<unknown>;
}

/**
 * Stubs GET /api/projects with the CT project (p1, SHIP) and the Design switch on or off (design review on too when `reviewOn`), as useDesignOn reads it: the
 * Feature page harness has no shell project.
 */
export async function stubDesignOn(page: Page, on: boolean, reviewOn = false) {
  await page.route('**/api/projects', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([
        {
          id: 'p1',
          key: 'SHIP',
          name: 'Shipping',
          role: 'admin',
          memberCount: 1,
          isOnlyAdmin: true,
          designEnabled: on,
          designReviewEnabled: on && reviewOn,
        },
      ]),
    }),
  );
}
