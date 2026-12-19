import { useState } from 'react';
import { ApiRequestError } from '@shiplean/core/api/client';
import type { DesignCommentDto } from '@shiplean/core/api/designReview';
import { useQueryClient } from '@tanstack/react-query';
import {
  designReviewKey,
  useReopenComment,
  useReplyToComment,
  useResolveComment,
} from '../../designReviewQueries';
import { useReview } from '../../reviewState';
import { designReviewTestIds as ids } from '../../testIds';
import { Chip } from '../../../../components/Chip';
import { Person } from '../card/Person';
import { writeErrorText } from '../card/errorText';

// The thread of one comment: the comment, its replies, and Reply, Resolve or Open again. The card and the outdated list both mount it.
// Page-supplied text and people's words are text only. Errors show inline (a phone's sheets sit above toasts), and there is no
// confirm step: Resolve and Open again are undone by each other. A reopen that gets a 409 means "already open": it refetches quietly.
export function Thread({ comment }: { comment: DesignCommentDto }) {
  const { projectId, itemKey, review } = useReview();
  const name = review.design.name;
  const client = useQueryClient();
  const [text, setText] = useState('');
  const reply = useReplyToComment(projectId, itemKey, name);
  const resolve = useResolveComment(projectId, itemKey, name);
  const reopen = useReopenComment(projectId, itemKey, name);
  const open = comment.resolved === null;
  const body = text.trim();
  const refetch = () =>
    client.invalidateQueries({ queryKey: designReviewKey(projectId, itemKey, name) });
  const reopenedAlready = reopen.error instanceof ApiRequestError && reopen.error.status === 409;
  const failure = reply.isError
    ? writeErrorText(reply.error, "The reply couldn't be posted. Try again.")
    : resolve.isError
      ? "This comment couldn't be resolved. Try again."
      : reopen.isError && !reopenedAlready
        ? "This comment couldn't be opened again. Try again."
        : null;

  const send = () => {
    if (body === '' || reply.isPending) return;
    reply.mutate(
      { workItemId: review.feature.id, commentId: comment.id, request: { body } },
      { onSuccess: () => setText('') },
    );
  };
  const target = { workItemId: review.feature.id, commentId: comment.id };

  return (
    <div data-testid={ids.thread} className="grid gap-2">
      <Entry
        author={comment.author}
        byAgent={comment.byAgent}
        label={comment.createdLabel}
        body={comment.body}
      />
      {comment.replies.map((item) => (
        <Entry
          key={item.id}
          author={item.author}
          byAgent={item.byAgent}
          label={item.createdLabel}
          body={item.body}
        />
      ))}
      {comment.resolved !== null && (
        <span
          data-testid={ids.threadResolvedMark}
          className="text-[length:var(--text-xs)] text-ink-muted"
        >
          Resolved by {comment.resolved.by}{' '}
          {comment.resolved.byAgent && (
            <>
              <Chip tone="accent">Agent</Chip>{' '}
            </>
          )}
          in v{comment.resolved.inVersion} · {comment.resolved.label}
        </span>
      )}
      {open && (
        <div data-testid={ids.threadReply} className="grid gap-2">
          <textarea
            data-testid={ids.threadReplyInput}
            aria-label="Reply"
            rows={1}
            placeholder="Reply"
            value={text}
            className="field h-auto w-full resize-y py-1.5"
            onChange={(event) => setText(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) send();
            }}
          />
        </div>
      )}
      {failure !== null && (
        <span
          data-testid={ids.threadError}
          role="alert"
          className="text-[length:var(--text-xs)] text-alert"
        >
          {failure}
        </span>
      )}
      <span className="flex items-center gap-1.5">
        {open && (
          <button
            type="button"
            data-testid={ids.threadReplySend}
            className="btn touch:min-h-(--touch-target)"
            disabled={body === '' || reply.isPending}
            onClick={send}
          >
            Reply
          </button>
        )}
        {open ? (
          <button
            type="button"
            data-testid={ids.threadResolve}
            className="btn touch:min-h-(--touch-target)"
            disabled={resolve.isPending}
            onClick={() => resolve.mutate(target)}
          >
            Resolve
          </button>
        ) : (
          <button
            type="button"
            data-testid={ids.threadReopen}
            className="btn touch:min-h-(--touch-target)"
            disabled={reopen.isPending}
            onClick={() =>
              reopen.mutate(target, {
                onError: (error) => {
                  if (error instanceof ApiRequestError && error.status === 409) void refetch();
                },
              })
            }
          >
            Open again
          </button>
        )}
      </span>
    </div>
  );
}

function Entry({
  author,
  byAgent,
  label,
  body,
}: {
  author: string;
  byAgent: boolean;
  label: string;
  body: string;
}) {
  return (
    <div data-testid={ids.threadComment} className="grid gap-0.5">
      <Person name={author} byAgent={byAgent} label={label} authorTestId={ids.threadAuthor} />
      <p
        data-testid={ids.threadBody}
        className="m-0 text-[length:var(--text-md)] break-words whitespace-pre-wrap"
      >
        {body}
      </p>
    </div>
  );
}
