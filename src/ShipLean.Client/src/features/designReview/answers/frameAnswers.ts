import { DESIGN_REVIEW_LIMITS } from '@shiplean/core/api/designReview';
import type { DesignAnswerDto, DesignAskDto } from '@shiplean/core/api/designReview';
import type { ParentMessage } from '../frame/frameMessages';
import type { PendingView } from './answerText';

export type AnswersMap = Extract<ParentMessage, { type: 'answers' }>['answers'];

/** The answer recorded for an ask: an earlier answer recorded as none for the same ref is not the ask's answer. */
export const settledAnswer = (
  answers: readonly DesignAnswerDto[],
  ref: string,
): DesignAnswerDto | null =>
  answers.find((answer) => answer.question === ref && answer.recordedAs !== 'none') ?? null;

/** What the frame is told: settled asks (done) and the picks waiting for Confirm (not done). */
export function frameAnswers(
  asks: readonly DesignAskDto[],
  answers: readonly DesignAnswerDto[],
  pendingViews: readonly PendingView[],
): AnswersMap {
  const map: AnswersMap = {};
  for (const ask of asks) {
    if (ask.settledLabel === null) continue;
    // Settled outside the design: no recorded value, so the option whose text is the settled label; '' only when none matches.
    const value =
      settledAnswer(answers, ask.ref)?.value ??
      ask.options.find((option) => option.label === ask.settledLabel)?.value ??
      '';
    map[ask.ref] = { value, label: ask.settledLabel, done: true };
  }
  for (const view of pendingViews) {
    if (view.choice.q === null) continue;
    map[view.choice.q] = {
      value: view.choice.value,
      label: view.shown.slice(0, DESIGN_REVIEW_LIMITS.choiceLabel),
      done: false,
    };
  }
  return map;
}
