import type { DesignAnswerDto, DesignAskDto } from '@shiplean/core/api/designReview';
import { useReview } from '../reviewState';
import { designReviewTestIds as ids } from '../testIds';

// An ask with no answer waiting: open, or settled (it shows its settled label and no Confirm, D35). Show scrolls the design to it.
export function AskRow({ ask, settled }: { ask: DesignAskDto; settled: DesignAnswerDto | null }) {
  const { send } = useReview();
  const done = ask.settledLabel !== null;
  const show = () =>
    send({
      sl: 1,
      type: 'goto',
      anchor: {
        selector: `[data-lavish-question="${ask.ref}"]`,
        name: null,
        textStart: null,
        textEnd: null,
        quote: '',
        snippet: '',
      },
    });
  return (
    <div
      data-testid={ids.answerRow}
      data-state={done ? 'settled' : 'open'}
      className="grid w-full grid-cols-[34px_minmax(0,1fr)_auto] items-start gap-x-2 gap-y-0.5 border-b border-edge/60 px-3 py-2"
    >
      <span
        data-testid={ids.answerRef}
        className={`justify-self-start rounded-[4px] border px-[5px] font-mono text-[10px] leading-4 font-bold ${done ? 'border-good bg-panel' : 'border-caution bg-caution/15'}`}
      >
        {ask.ref}
      </span>
      <span data-testid={ids.answerText} className="text-[length:var(--text-sm)] text-ink-muted">
        {ask.text}
      </span>
      <button
        type="button"
        data-testid={ids.answerShow}
        className="cursor-pointer border-0 bg-transparent p-0 text-[length:var(--text-xs)] text-signal underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:min-w-[var(--touch-target)] touch:items-center touch:justify-center"
        onClick={show}
      >
        Show
      </button>
      {done ? (
        <>
          <span
            data-testid={ids.answerLabel}
            className="col-span-2 col-start-2 font-medium touch:text-[length:var(--text-body-touch)]"
          >
            {ask.settledLabel}
          </span>
          <span
            data-testid={ids.answerState}
            className="col-span-2 col-start-2 flex items-center gap-1.5 text-[length:var(--text-xs)] text-ink-muted"
          >
            <span aria-hidden className="size-2 rounded-full bg-good" />
            {settled === null ? 'Answered' : `${settled.author} · ${settled.createdLabel}`}
          </span>
        </>
      ) : (
        <span
          data-testid={ids.answerState}
          className="col-span-2 col-start-2 text-[length:var(--text-xs)] text-ink-muted"
        >
          {ask.kind === 'question' ? 'No answer yet' : 'Open, going with recommended'}
        </span>
      )}
    </div>
  );
}
