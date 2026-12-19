import { afterEach, describe, expect, test, vi } from 'vitest';
import agentFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-agent.json';
import agentReplyFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-agent-reply.json';
import anchorFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-anchor.json';
import answerFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-answer.json';
import askFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-ask.json';
import batchStatesFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-batch-states.json';
import commentFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-comment.json';
import limitsFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-limits.json';
import requestsFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-requests.json';
import reviewFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-review.json';
import reviewNoAgentFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-review-no-agent.json';
import sessionStatesFixture from '../../../ShipLean.TestSupport/DtoFixtures/designReview/design-session-states.json';
import frame from '../../../ShipLean.TestSupport/DtoFixtures/design/mockup-frame.json';
import attachments from '../../../ShipLean.TestSupport/DtoFixtures/attachments/attachments.json';
import {
  DESIGN_REVIEW_LIMITS,
  createDesignFrame,
  endDesignSession,
  fetchDesignReview,
  postDesignAnswer,
  postDesignComment,
  postDesignReply,
  reopenDesignComment,
  resolveDesignComment,
  sendDesignBatch,
  setDesignMark,
  type DesignAgentDto,
  type DesignAgentReply,
  type DesignAnchor,
  type DesignAnswerDto,
  type DesignAnswerRequest,
  type DesignAskDto,
  type DesignBatchRequest,
  type DesignBatchState,
  type DesignCommentDto,
  type DesignCommentRequest,
  type DesignMarkRequest,
  type DesignReplyRequest,
  type DesignReviewDto,
  type DesignSessionEndRequest,
  type DesignSessionState,
} from './designReview';
import { noContent, sent, stubFetch } from '../test-support/fetchStub';

// Typecheck fails if a fixture lacks a field, has one of the wrong type, or has one the type doesn't declare.
type DeepWiden<T> = T extends string
  ? string
  : T extends number
    ? number
    : T extends boolean
      ? boolean
      : T extends readonly (infer U)[]
        ? DeepWiden<U>[]
        : T extends object
          ? { [K in keyof T]: DeepWiden<T[K]> }
          : T;

type NoExtraKeys<U, T> = U extends readonly (infer UE)[]
  ? T extends readonly (infer TE)[]
    ? NoExtraKeys<UE, TE>[]
    : U
  : U extends object
    ? T extends object
      ? { [K in keyof U]: K extends keyof T ? NoExtraKeys<U[K], T[K]> : never }
      : U
    : U;

function typed<T>() {
  return <U extends DeepWiden<T>>(value: U & NoExtraKeys<U, DeepWiden<T>>): DeepWiden<T> => value;
}

test('designReview_ShouldTypeEveryFixture', () => {
  const review = typed<DesignReviewDto>()(reviewFixture);
  const noAgent = typed<DesignReviewDto>()(reviewNoAgentFixture);
  const wholeAnchor = typed<DesignAnchor>()(anchorFixture.whole);
  typed<DesignAnchor>()(anchorFixture.range);
  typed<DesignAskDto>()(askFixture.decision);
  typed<DesignAskDto>()(askFixture.question);
  const answers = typed<DesignAnswerDto[]>()(answerFixture);
  const comments = typed<DesignCommentDto[]>()(commentFixture);
  const agent = typed<DesignAgentDto>()(agentFixture);
  typed<DesignAnswerRequest>()(requestsFixture.answer);
  typed<DesignAnswerRequest>()(requestsFixture.answerNoQuestion);
  typed<DesignCommentRequest>()(requestsFixture.comment);
  typed<DesignReplyRequest>()(requestsFixture.reply);
  typed<DesignBatchRequest>()(requestsFixture.batch);
  typed<DesignBatchRequest>()(requestsFixture.batchNoMessage);
  typed<DesignSessionEndRequest>()(requestsFixture.sessionEnd);
  typed<DesignMarkRequest>()(requestsFixture.mark);
  const reply = typed<DesignAgentReply>()(agentReplyFixture);
  const sessionStates = typed<DesignSessionState[]>()(sessionStatesFixture);
  const batchStates = typed<DesignBatchState[]>()(batchStatesFixture);

  expect(review.design.name.length).toBeGreaterThan(100);
  expect(review.comments[0]?.anchor.quote).toHaveLength(DESIGN_REVIEW_LIMITS.quote);
  expect(noAgent.agent).toBeNull();
  expect(wholeAnchor.quote).toHaveLength(500);
  expect(answers.map((a) => a.recordedAs)).toEqual(['decision', 'question', 'none']);
  expect(comments[1]?.resolved?.byAgent).toBe(true);
  expect(agent.batches.map((b) => b.state)).toEqual(['returned', 'refused']);
  expect(reply.replies.map((r) => r.changed)).toEqual([true, false]);
  expect(sessionStates).toEqual(['none', 'working', 'waiting', 'refused', 'failed']);
  expect(batchStates).toEqual(['sending', 'working', 'returned', 'refused', 'failed']);
});

test('designReviewLimits_ShouldMatchTheFixture', () => {
  expect(DESIGN_REVIEW_LIMITS).toEqual(limitsFixture);
});

describe('design review client', () => {
  afterEach(() => vi.unstubAllGlobals());
  const json = (body: unknown) =>
    stubFetch(
      new Response(JSON.stringify(body), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    );

  test('fetchDesignReview_ShouldGetTheReviewByName', async () => {
    const fetchStub = json(reviewFixture);

    await fetchDesignReview('proj', 'SHIP-104', 'my design.html');

    expect(sent(fetchStub).url).toBe(
      '/api/projects/proj/design/reviews/SHIP-104?name=my%20design.html',
    );
    expect(sent(fetchStub).method).toBe('GET');
  });

  test('createDesignFrame_ShouldPostToTheFrameRouteWithReopenOffByDefault', async () => {
    const fetchStub = json(frame);

    await createDesignFrame('proj', 'SHIP-104', 'a.html');

    expect(sent(fetchStub).url).toBe(
      '/api/projects/proj/design/reviews/SHIP-104/frame?name=a.html&reopen=false',
    );
    expect(sent(fetchStub).method).toBe('POST');
  });

  test('createDesignFrame_WhenReopening_ShouldSendReopenTrue', async () => {
    const fetchStub = json(frame);

    await createDesignFrame('proj', 'SHIP-104', 'a.html', true);

    expect(sent(fetchStub).url).toBe(
      '/api/projects/proj/design/reviews/SHIP-104/frame?name=a.html&reopen=true',
    );
  });

  test('postDesignAnswer_ShouldPostTheAnswer', async () => {
    const fetchStub = json(answerFixture[0]);

    await postDesignAnswer('item-1', requestsFixture.answer);

    expect(sent(fetchStub).url).toBe('/api/work-items/item-1/design/answers');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(requestsFixture.answer);
  });

  test('postDesignComment_ShouldPostTheComment', async () => {
    const fetchStub = json(commentFixture[0]);

    await postDesignComment('item-1', requestsFixture.comment);

    expect(sent(fetchStub).url).toBe('/api/work-items/item-1/design/comments');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(requestsFixture.comment);
  });

  test('postDesignReply_ShouldPostToTheCommentsReplies', async () => {
    const fetchStub = json(commentFixture[0]);

    await postDesignReply('item-1', 'c-1', requestsFixture.reply);

    expect(sent(fetchStub).url).toBe('/api/work-items/item-1/design/comments/c-1/replies');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(requestsFixture.reply);
  });

  test('resolveDesignComment_ShouldPostToResolve', async () => {
    const fetchStub = json(commentFixture[1]);

    await resolveDesignComment('item-1', 'c-1');

    expect(sent(fetchStub).url).toBe('/api/work-items/item-1/design/comments/c-1/resolve');
    expect(sent(fetchStub).method).toBe('POST');
  });

  test('reopenDesignComment_ShouldPostToReopen', async () => {
    const fetchStub = json(commentFixture[0]);

    await reopenDesignComment('item-1', 'c-1');

    expect(sent(fetchStub).url).toBe('/api/work-items/item-1/design/comments/c-1/reopen');
    expect(sent(fetchStub).method).toBe('POST');
  });

  test('sendDesignBatch_ShouldPostTheBatch', async () => {
    const fetchStub = json(agentFixture.batches[0]);

    await sendDesignBatch('item-1', requestsFixture.batch);

    expect(sent(fetchStub).url).toBe('/api/work-items/item-1/design/batches');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(requestsFixture.batch);
  });

  test('endDesignSession_ShouldPostToSessionEnd', async () => {
    const fetchStub = stubFetch(noContent());

    await endDesignSession('item-1', requestsFixture.sessionEnd);

    expect(sent(fetchStub).url).toBe('/api/work-items/item-1/design/session/end');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(requestsFixture.sessionEnd);
  });

  test('setDesignMark_ShouldPostTheMarkToTheAttachment', async () => {
    const fetchStub = json(attachments.attachments[0]);

    await setDesignMark('att-1', true);

    expect(sent(fetchStub).url).toBe('/api/attachments/att-1/design');
    expect(sent(fetchStub).method).toBe('POST');
    expect(sent(fetchStub).body).toEqual(requestsFixture.mark);
  });
});
