const plural = (count: number, one: string) => `${count} ${one}${count === 1 ? '' : 's'}`;

/** "19 screens and 1 page": a part with nothing in it is left out. */
export function stripCounts(screenCount: number, pageCount: number): string {
  return [
    screenCount > 0 ? plural(screenCount, 'screen') : null,
    pageCount > 0 ? plural(pageCount, 'page') : null,
  ]
    .filter((part) => part !== null)
    .join(' and ');
}
