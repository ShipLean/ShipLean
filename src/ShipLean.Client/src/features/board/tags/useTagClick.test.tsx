import { act, useEffect } from 'react';
import { createRoot } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { BoardFilterQuery } from '../boardApi';

const shell = vi.hoisted(() => ({ touch: false }));
vi.mock('../../../touch/useTouchShell', () => ({
  useTouchShell: () => ({ touch: shell.touch, viewport: shell.touch ? 'phone' : 'desktop' }),
}));

const { useTagClick } = await import('./useTagClick');

type Click = ReturnType<typeof useTagClick>;
(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;
const held: { click: Click } = { click: undefined };
let container: HTMLElement;

function Probe({ filter, onFilter, onOpenFilter }: Parameters<typeof useTagClick>[0]) {
  const result = useTagClick({
    projectId: 'p1',
    level: 'features',
    filter,
    onFilter,
    onOpenFilter,
  });
  useEffect(() => {
    held.click = result;
  });
  return null;
}

async function mount(filter: BoardFilterQuery) {
  const onFilter = vi.fn();
  const onOpenFilter = vi.fn();
  const root = createRoot(container);
  await act(async () => {
    root.render(
      <Probe
        projectId="p1"
        level="features"
        filter={filter}
        onFilter={onFilter}
        onOpenFilter={onOpenFilter}
      />,
    );
  });
  return { onFilter, onOpenFilter };
}

beforeEach(() => {
  shell.touch = false;
  held.click = undefined;
  container = document.createElement('div');
  document.body.append(container);
});
afterEach(() => {
  container.remove();
});

test('useTagClick_WhenATagIsTurnedOn_ShouldFilterAndOpenTheBar', async () => {
  const { onFilter, onOpenFilter } = await mount({ q: 'x' });
  held.click?.('Design');
  expect(onFilter).toHaveBeenCalledExactlyOnceWith({ q: 'x', tag: ['Design'] });
  expect(onOpenFilter).toHaveBeenCalledTimes(1);
});

test('useTagClick_WhenATagIsTurnedOff_ShouldOnlyFilter', async () => {
  const { onFilter, onOpenFilter } = await mount({ tag: ['Design'] });
  held.click?.('design');
  expect(onFilter).toHaveBeenCalledExactlyOnceWith({});
  expect(onOpenFilter).not.toHaveBeenCalled();
});

test('useTagClick_AtTouchWidths_ShouldGiveBackUndefined', async () => {
  shell.touch = true;
  await mount({});
  expect(held.click).toBeUndefined();
});
