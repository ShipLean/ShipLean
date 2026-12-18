import type { DesignCheckState } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';

const words: Record<DesignCheckState, string> = {
  pass: 'Pass',
  fail: 'Fail',
  claimed: 'Claimed',
  notReported: 'Not reported',
};

const markClass: Record<DesignCheckState, string> = {
  pass: 'bg-good text-panel',
  fail: 'bg-alert text-panel',
  claimed: 'text-good shadow-[inset_0_0_0_1.5px_var(--color-good)]',
  notReported: 'text-transparent shadow-[inset_0_0_0_1.5px_var(--color-ink-muted)]',
};

const symbol: Record<DesignCheckState, string> = {
  pass: '✓',
  fail: '✕',
  claimed: '✓',
  notReported: '',
};

// A result: its own mark and its word, so colour is never the only signal.
export function CheckResult({ state }: { state: DesignCheckState }) {
  return (
    <span
      data-testid={designTestIds.checkResult}
      data-state={state}
      className={`inline-flex items-center gap-1.5 font-medium ${state === 'notReported' ? 'text-ink-muted' : ''}`}
    >
      <span
        aria-hidden="true"
        className={`inline-grid size-[15px] flex-none place-items-center rounded-full text-[9px] leading-none font-bold ${markClass[state]}`}
      >
        {symbol[state]}
      </span>
      {words[state]}
    </span>
  );
}
