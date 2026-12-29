import { Link } from 'react-router-dom';
import { postBoardOpenedFromItem, type BoardLinkOrigin } from '@shiplean/core/api/usageApi';

// "Open on board" in the fields strip of an Epic (its Features board) and of a Feature (its task board).
export function BoardLink({
  projectId,
  to,
  from,
  title,
  testId,
}: {
  projectId: string;
  to: string;
  from: BoardLinkOrigin;
  title: string;
  testId: string;
}) {
  return (
    <Link
      to={to}
      data-testid={testId}
      title={title}
      className="inline-flex h-7 items-center gap-1.5 justify-self-start text-[length:var(--text-sm)] font-medium whitespace-nowrap text-signal hover:underline touch:h-[var(--touch-target)]"
      onClick={() => void postBoardOpenedFromItem(projectId, from).catch(() => undefined)}
    >
      <BoardIcon />
      Open on board
    </Link>
  );
}

function BoardIcon() {
  return (
    <svg
      aria-hidden="true"
      viewBox="0 0 16 16"
      width={13}
      height={13}
      fill="none"
      stroke="currentColor"
      strokeWidth="1.5"
    >
      <rect x="2" y="2.5" width="12" height="11" rx="1.5" />
      <path d="M6 2.5v11M10 2.5v11" />
    </svg>
  );
}
