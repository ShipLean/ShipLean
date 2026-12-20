import { useAddComment } from '../../designReviewQueries';
import { useReview } from '../../reviewState';
import { designReviewTestIds as ids } from '../../testIds';
import { Avatar } from '../../../../components/Avatar';
import { useMe } from '../../../shell/useShellQueries';
import { writeErrorText } from './errorText';

// Writes a comment on the picked part (D14). The text is the shell's `draft`, so it stays when the card unmounts: the part leaving
// the page, or a choice switching a phone from Comments to Answers (D33). Nothing is posted before Comment.
export function Composer({ gone = false }: { gone?: boolean }) {
  const { projectId, itemKey, review, pick, setPick, setSelectedId, shownDesign, draft, setDraft } =
    useReview();
  const me = useMe().data;
  const add = useAddComment(projectId, itemKey, review.design.name);
  if (pick === null) return null;
  const { anchor } = pick;
  const body = draft.trim();

  const cancel = () => {
    setPick(null);
    setDraft('');
  };
  const post = () => {
    if (body === '' || add.isPending) return;
    add.mutate(
      {
        workItemId: review.feature.id,
        request: {
          designName: review.design.name,
          attachmentId: shownDesign.attachmentId,
          anchor,
          body,
        },
      },
      {
        onSuccess: (comment) => {
          setPick(null);
          setDraft('');
          setSelectedId(comment.id);
        },
      },
    );
  };

  return (
    <div className="grid gap-2">
      <span className="flex min-w-0 items-center gap-1.5 text-[length:var(--text-sm)]">
        {me !== undefined && (
          <Avatar name={me.name} initials={me.initials} avatarColour={me.avatarColour} size="lg" />
        )}
        <span className="text-ink-muted">On</span>
        <b data-testid={ids.cardQuote} className="min-w-0 truncate">
          {anchor.quote || anchor.name || anchor.selector}
        </b>
      </span>
      {gone && (
        <span role="status" className="text-[length:var(--text-xs)] text-ink-muted">
          This part isn&apos;t in this version. The comment will be posted as outdated.
        </span>
      )}
      <textarea
        data-testid={ids.cardInput}
        aria-label="Comment"
        rows={3}
        autoFocus
        placeholder="Comment. @ to mention someone"
        value={draft}
        className="field h-auto w-full resize-y py-1.5"
        onChange={(event) => setDraft(event.target.value)}
        onKeyDown={(event) => {
          if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) post();
          if (event.key === 'Escape') cancel();
        }}
      />
      {add.isError && (
        <span
          data-testid={ids.cardError}
          role="alert"
          className="text-[length:var(--text-xs)] text-alert"
        >
          {writeErrorText(add.error, "The comment couldn't be posted. Try again.")}
        </span>
      )}
      <span className="flex items-center gap-1.5">
        <button
          type="button"
          data-testid={ids.cardPost}
          className="btn-signal touch:min-h-(--touch-target)"
          disabled={body === '' || add.isPending}
          onClick={post}
        >
          Comment
        </button>
        <button type="button" data-testid={ids.cardCancel} className="btn-plain" onClick={cancel}>
          Cancel
        </button>
        <span className="ml-auto text-[length:var(--text-xs)] text-ink-muted touch:hidden">
          Ctrl+Enter
        </span>
      </span>
    </div>
  );
}
