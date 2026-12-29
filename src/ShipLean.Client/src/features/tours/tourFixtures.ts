import type { MeDto } from '@shiplean/core/api/me';
import type { Page } from 'playwright';

// Stubs for the component tests of guided tours (page.route answers; nothing here is production code).
export interface TourStubs {
  // Also answers GET /api/me with this, its tours.seen replaced by the last saved body.
  me?: MeDto;
  // Called with the body of each PUT of the tours preference, refused ones too.
  onSaved?: (seen: Record<string, number>) => void;
  // Answer the PUT with a validation error.
  fail?: boolean;
}

// Register after stubShell: the last registered route answers first.
export async function stubTours(page: Page, { me, onSaved, fail }: TourStubs = {}) {
  let saved = me?.tours.seen;
  await page.route('**/api/me/preferences/tours', async (route) => {
    if (route.request().method() !== 'PUT') return route.fallback();
    const body = route.request().postDataJSON() as Record<string, number>;
    if (!fail) saved = body;
    onSaved?.(body);
    return fail
      ? route.fulfill({
          status: 400,
          contentType: 'application/json',
          body: JSON.stringify({ error: 'Nope.', code: 'validation' }),
        })
      : route.fulfill({ status: 204 });
  });
  if (!me) return;
  await page.route('**/api/me', (route) =>
    route.request().method() === 'GET'
      ? route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({ ...me, tours: { ...me.tours, seen: saved } }),
        })
      : route.fallback(),
  );
}
