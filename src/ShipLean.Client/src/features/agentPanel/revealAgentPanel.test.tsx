import { act, type ReactNode } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { AgentPanel } from './AgentPanel';
import { clearReveal, pendingReveal, revealAgentPanel } from './revealAgentPanel';

vi.mock('./agentPanelApi', () => ({
  useAgentPanel: () => ({
    query: { data: { visible: true, sessions: [], availability: { canStart: false } } },
    start: { error: null },
    stop: { error: null },
  }),
}));

const project = { id: 'p1', key: 'SHIP' } as ProjectDto;
// The items whose panel was scrolled into view, in order.
const scrolled: (string | undefined)[] = [];
let root: Root;

const panel = (itemKey: string): ReactNode => (
  <div key={itemKey} data-item={itemKey}>
    <AgentPanel project={project} itemKey={itemKey} />
  </div>
);
const draw = (...keys: string[]) => act(() => root.render(<>{keys.map(panel)}</>));

beforeEach(() => {
  vi.useFakeTimers();
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  scrolled.length = 0;
  Element.prototype.scrollIntoView = function (this: Element) {
    scrolled.push(this.closest<HTMLElement>('[data-item]')?.dataset.item);
  };
  root = createRoot(document.body.appendChild(document.createElement('div')));
});
afterEach(() => {
  act(() => root.unmount());
  act(() => clearReveal());
  document.body.replaceChildren();
  vi.useRealTimers();
});

test('RevealAgentPanel_WhenAnotherItemsPanelIsOnThePage_ShouldWaitForItsOwn', () => {
  draw('SHIP-1');

  act(() => void revealAgentPanel('SHIP-2'));
  expect(scrolled).toEqual([]);
  expect(pendingReveal()).toBe('SHIP-2');

  draw('SHIP-1', 'SHIP-2');
  expect(scrolled).toEqual(['SHIP-2']);
  expect(pendingReveal()).toBeNull();
});

test('RevealAgentPanel_WhenThePanelIsAlreadyThere_ShouldScrollItAtOnce', () => {
  draw('SHIP-1');

  act(() => void revealAgentPanel('SHIP-1'));

  expect(scrolled).toEqual(['SHIP-1']);
  expect(pendingReveal()).toBeNull();
});

test('RevealAgentPanel_WhenNoPanelComes_ShouldForgetTheRequestAfterTheLimit', () => {
  revealAgentPanel('SHIP-2');
  vi.advanceTimersByTime(9_999);
  expect(pendingReveal()).toBe('SHIP-2');

  vi.advanceTimersByTime(1);

  expect(pendingReveal()).toBeNull();
});

test.each(['pointerdown', 'wheel', 'keydown', 'touchstart'])(
  'RevealAgentPanel_When%sComesFirst_ShouldForgetTheRequest',
  (type) => {
    revealAgentPanel('SHIP-2');

    window.dispatchEvent(new Event(type));

    expect(pendingReveal()).toBeNull();
  },
);

test('RevealAgentPanel_WhenCalledAgain_ShouldReplaceTheFirstRequest', () => {
  const cancelFirst = revealAgentPanel('SHIP-1');
  const cancelSecond = revealAgentPanel('SHIP-2');

  draw('SHIP-1');
  cancelFirst();
  expect(scrolled).toEqual([]);
  expect(pendingReveal()).toBe('SHIP-2');

  cancelSecond();
  expect(pendingReveal()).toBeNull();
});
