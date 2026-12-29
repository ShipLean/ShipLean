import { expect } from '@playwright/experimental-ct-react';

// The part of Playwright's Locator used here (the CT package does not export the type).
interface Locator {
  boundingBox(): Promise<{ x: number; width: number } | null>;
  evaluate(read: (element: Element) => number): Promise<number>;
}

/** Nothing of the part is cut off: it ends inside the box, and the box holds all of its content. */
export async function expectInside(box: Locator, part: Locator) {
  const outer = (await box.boundingBox())!;
  const inner = (await part.boundingBox())!;
  expect(inner.x + inner.width).toBeLessThanOrEqual(outer.x + outer.width);
  expect(
    await box.evaluate((element) => element.scrollWidth - element.clientWidth),
  ).toBeLessThanOrEqual(0);
}
