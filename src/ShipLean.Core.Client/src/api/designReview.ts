// Design review: a design (an HTML attachment marked as a design) opened for review, its answers, comments and agent batches.
// C#: ShipLean.Contracts.DesignReview. Nothing is omitted: absent values are null. Dates are server labels, never instants.
// `anchor.name`, `anchor.quote`, `anchor.snippet` and a choice's label come from the page: show them as text only, never as HTML.
import type { AttachmentDto } from './attachments';
import { api } from './client';
import type { MockupFrameDto } from './design';

/** C#: DesignReviewLimits. Page-supplied text is cut to these. */
export const DESIGN_REVIEW_LIMITS = {
  selector: 1000,
  name: 200,
  quote: 500,
  snippet: 2000,
  commentBody: 10000,
  batchMessage: 10000,
  batchItems: 200,
  choiceValue: 10000,
  choiceLabel: 200,
  choiceQuestion: 200,
} as const;

/** What a DesignReviewChanged event says moved (C#: DesignReviewChange). */
export type DesignReviewChange = 'answers' | 'comments' | 'batch' | 'version';

/** Whether a choice names a decision (D<n>) or a question (Q<n>) on the Feature (C#: DesignAskKind). */
export type DesignAskKind = 'decision' | 'question';

/** What confirming an answer recorded (C#: DesignAnswerRecord). */
export type DesignAnswerRecord = 'decision' | 'question' | 'none';

/** C#: DesignSessionState. */
export type DesignSessionState = 'none' | 'working' | 'waiting' | 'refused' | 'failed';

/** C#: DesignBatchState. */
export type DesignBatchState = 'sending' | 'working' | 'returned' | 'refused' | 'failed';

/** Where a comment sits: the part's CSS selector, its own name, the text range inside it, the quoted words and a short snippet. */
export interface DesignAnchor {
  selector: string;
  name: string | null;
  textStart: number | null;
  textEnd: number | null;
  quote: string;
  snippet: string;
}

export interface DesignReviewFeatureDto {
  id: string;
  key: string;
  title: string;
}

/** The current version. `version` counts the rows with that name on the item, archived included, oldest first. */
export interface DesignVersionDto {
  name: string;
  attachmentId: string;
  version: number;
  versions: number;
  uploadedLabel: string;
  uploadedBy: string | null;
}

/** For a decision `value` is `recommended`, `alternative:1`...; `label` is the ask's own option text, never the page's. */
export interface DesignAskOptionDto {
  value: string;
  label: string;
}

/** `ref` is `D4` or `Q2`. `settledLabel` is set once the ask is answered. */
export interface DesignAskDto {
  ref: string;
  kind: DesignAskKind;
  number: number;
  text: string;
  options: DesignAskOptionDto[];
  settledLabel: string | null;
}

export interface DesignAnswerDto {
  id: string;
  question: string | null;
  value: string;
  label: string;
  recordedAs: DesignAnswerRecord;
  author: string;
  createdLabel: string;
  sent: boolean;
}

export interface DesignReplyDto {
  id: string;
  body: string;
  author: string;
  byAgent: boolean;
  createdLabel: string;
  sent: boolean;
}

export interface DesignResolvedDto {
  by: string;
  byAgent: boolean;
  inVersion: number;
  label: string;
}

/** `resolved` is null while the comment is open. */
export interface DesignCommentDto {
  id: string;
  attachmentId: string;
  version: number;
  anchor: DesignAnchor;
  body: string;
  author: string;
  byAgent: boolean;
  createdLabel: string;
  sent: boolean;
  resolved: DesignResolvedDto | null;
  replies: DesignReplyDto[];
}

export interface DesignBatchDto {
  id: string;
  version: number;
  sentBy: string;
  sentLabel: string;
  state: DesignBatchState;
  detail: string | null;
  returnedVersion: number | null;
  answers: number;
  comments: number;
}

/** `nextBatch`: every answer, comment and reply id not yet sent. `olderOpen`: open comments sent earlier, offered unticked. */
export interface DesignAgentDto {
  state: DesignSessionState;
  detail: string | null;
  nextBatch: string[];
  olderOpen: string[];
  batches: DesignBatchDto[];
}

/** GET /api/projects/{projectId}/design/reviews/{itemKey}?name=. `agent` is null when the project has no agent connection. */
export interface DesignReviewDto {
  feature: DesignReviewFeatureDto;
  design: DesignVersionDto;
  asks: DesignAskDto[];
  answers: DesignAnswerDto[];
  comments: DesignCommentDto[];
  agent: DesignAgentDto | null;
  /** What the page calls the agent: one name from the server. */
  agentName: string;
}

export interface DesignAnswerRequest {
  designName: string;
  attachmentId: string;
  question: string | null;
  value: string;
  label: string;
}

export interface DesignCommentRequest {
  designName: string;
  attachmentId: string;
  anchor: DesignAnchor;
  body: string;
}

export interface DesignReplyRequest {
  body: string;
}

export interface DesignBatchRequest {
  designName: string;
  items: string[];
  message: string | null;
}

export interface DesignSessionEndRequest {
  designName: string;
}

export interface DesignMarkRequest {
  design: boolean;
}

/** The agent's JSON, the fenced `shiplean-design-reply` block that ends its turn. */
export interface DesignAgentReplyItem {
  comment: string;
  changed: boolean;
  reply: string;
}

export interface DesignAgentReply {
  replies: DesignAgentReplyItem[];
  summary: string | null;
}

const reviewPath = (projectId: string, itemKey: string) =>
  `/api/projects/${encodeURIComponent(projectId)}/design/reviews/${encodeURIComponent(itemKey)}`;

const designPath = (workItemId: string) =>
  `/api/work-items/${encodeURIComponent(workItemId)}/design`;

const commentPath = (workItemId: string, commentId: string) =>
  `${designPath(workItemId)}/comments/${encodeURIComponent(commentId)}`;

export const fetchDesignReview = (projectId: string, itemKey: string, name: string) =>
  api.get<DesignReviewDto>(`${reviewPath(projectId, itemKey)}?name=${encodeURIComponent(name)}`);

/** `reopen` is true when the page re-mints for a new version or an expired token: it is not counted as an open. */
export const createDesignFrame = (
  projectId: string,
  itemKey: string,
  name: string,
  reopen = false,
) =>
  api.post<MockupFrameDto>(
    `${reviewPath(projectId, itemKey)}/frame?name=${encodeURIComponent(name)}&reopen=${String(reopen)}`,
  );

export const postDesignAnswer = (workItemId: string, request: DesignAnswerRequest) =>
  api.post<DesignAnswerDto>(`${designPath(workItemId)}/answers`, request);

export const postDesignComment = (workItemId: string, request: DesignCommentRequest) =>
  api.post<DesignCommentDto>(`${designPath(workItemId)}/comments`, request);

export const postDesignReply = (
  workItemId: string,
  commentId: string,
  request: DesignReplyRequest,
) => api.post<DesignCommentDto>(`${commentPath(workItemId, commentId)}/replies`, request);

export const resolveDesignComment = (workItemId: string, commentId: string) =>
  api.post<DesignCommentDto>(`${commentPath(workItemId, commentId)}/resolve`);

export const reopenDesignComment = (workItemId: string, commentId: string) =>
  api.post<DesignCommentDto>(`${commentPath(workItemId, commentId)}/reopen`);

export const sendDesignBatch = (workItemId: string, request: DesignBatchRequest) =>
  api.post<DesignBatchDto>(`${designPath(workItemId)}/batches`, request);

export const endDesignSession = (workItemId: string, request: DesignSessionEndRequest) =>
  api.post<void>(`${designPath(workItemId)}/session/end`, request);

export const setDesignMark = (attachmentId: string, design: boolean) =>
  api.post<AttachmentDto>(`/api/attachments/${encodeURIComponent(attachmentId)}/design`, {
    design,
  } satisfies DesignMarkRequest);
