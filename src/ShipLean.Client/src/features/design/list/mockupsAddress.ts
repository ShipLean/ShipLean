import type { MockupLabel } from '@shiplean/core/api/design';

export const MOCKUP_LABELS: { id: MockupLabel; words: string }[] = [
  { id: 'proposed', words: 'Proposed' },
  { id: 'inProgress', words: 'In progress' },
  { id: 'shipped', words: 'Shipped' },
  { id: 'dropped', words: 'Dropped' },
];

/** The label in `?label=`; all (null) when it is absent or not a label. */
export function parseMockupsLabel(params: URLSearchParams): MockupLabel | null {
  const value = params.get('label');
  return MOCKUP_LABELS.find((label) => label.id === value)?.id ?? null;
}

/** The address with the label filter changed; null drops the parameter. */
export function withMockupsLabel(
  params: URLSearchParams,
  label: MockupLabel | null,
): URLSearchParams {
  const next = new URLSearchParams(params);
  if (label === null) next.delete('label');
  else next.set('label', label);
  return next;
}

const plural = (count: number, one: string) => `${count} ${one}${count === 1 ? '' : 's'}`;

/** "19 screens, 1 page": a part with nothing in it is left out. */
export function mockupCounts(screenCount: number, pageCount: number): string {
  return [
    screenCount > 0 ? plural(screenCount, 'screen') : null,
    pageCount > 0 ? plural(pageCount, 'page') : null,
  ]
    .filter((part) => part !== null)
    .join(', ');
}
