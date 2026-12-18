import type { DraftLink } from '../form/draft';
import { LinkCardBadge } from './LinkCardBadge';
import { Link } from 'react-router-dom';
import { TypeIcon } from '../../../components/TypeIcon';
import { routePath } from '../../../routes';
import { ItemLink } from '../../itemPeek/ItemLink';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';
import { deskKey, deskRow, deskTitle } from './linkListClasses';
import { isWebUrl, linkTypeLabels, MEETING_TYPE } from './linkTypes';

const rowButton =
  'size-6 touch:size-[var(--touch-target)] rounded-control text-ink-muted hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal';

// One link: its type (only for screen readers: the group heading above the rows shows it), its target, the pull or merge request state a webhook reported (with "auto" when the webhook
// added the link) and, for a link not saved yet, a note that it is waiting for Save. On desktop it is a row of the
// bordered list (linkListClasses); at touch a loose row.
export function LinkRow({
  link,
  projectKey,
  onEdit,
  onRemove,
}: {
  link: DraftLink;
  projectKey: string;
  onEdit: () => void;
  onRemove: () => void;
}) {
  const { touch } = useTouchShell();
  const row = touch
    ? 'flex items-center gap-2 text-[length:var(--text-sm)] touch:min-h-[var(--touch-target)]'
    : deskRow;
  if (link.meeting && link.key !== null) {
    // A linked meeting sits in the Meetings group: its date where other rows show a state, its summary on hover over the title.
    return (
      <li data-testid={ids.linkRow} data-link-type={link.type} className={row}>
        <TypeIcon type={MEETING_TYPE} />
        <span className={touch ? 'font-semibold touch:whitespace-nowrap' : deskKey}>
          {link.key}
        </span>
        <Link
          data-testid={ids.linkMeeting}
          to={routePath('meeting', { key: projectKey, meetingKey: link.key })}
          title={link.meeting.summary ?? undefined}
          className={
            touch
              ? 'truncate text-signal hover:underline touch:flex touch:min-h-[var(--touch-target)] touch:items-center touch:overflow-visible touch:whitespace-normal'
              : `${deskTitle} text-ink hover:text-signal hover:underline`
          }
        >
          {link.title}
        </Link>
        <span
          data-testid={ids.linkMeetingAt}
          className="ml-auto shrink-0 text-[length:var(--text-xs)] whitespace-nowrap text-ink-muted tabular-nums"
        >
          {link.meeting.startedAtLabel}
        </span>
        <button
          type="button"
          data-testid={ids.linkRemove}
          aria-label="Remove link"
          className={rowButton}
          onClick={onRemove}
        >
          ✕
        </button>
      </li>
    );
  }
  const target =
    link.type === 'url' ? (
      link.url !== null && isWebUrl(link.url) ? (
        <a
          href={link.url}
          target="_blank"
          rel="noopener noreferrer"
          title={link.url}
          className={
            touch
              ? 'truncate text-signal hover:underline touch:flex touch:min-h-[var(--touch-target)] touch:items-center touch:overflow-visible touch:whitespace-normal touch:[overflow-wrap:anywhere]'
              : `${deskTitle} text-ink hover:text-signal hover:underline`
          }
        >
          {link.title || link.url}
        </a>
      ) : (
        <span
          className={
            touch
              ? 'truncate touch:overflow-visible touch:whitespace-normal touch:[overflow-wrap:anywhere]'
              : deskTitle
          }
        >
          {link.title || link.url}
        </span>
      )
    ) : (
      <>
        {link.key === null ? (
          <span className={touch ? 'font-semibold touch:whitespace-nowrap' : deskKey}>
            {link.key}
          </span>
        ) : (
          <ItemLink
            projectKey={projectKey}
            itemKey={link.key}
            className={
              touch
                ? 'font-semibold text-signal hover:underline touch:inline-flex touch:min-h-[var(--touch-target)] touch:shrink-0 touch:items-center touch:whitespace-nowrap'
                : deskKey
            }
          >
            {link.key}
          </ItemLink>
        )}
        <span
          className={
            touch
              ? 'truncate touch:min-w-0 touch:overflow-visible touch:whitespace-normal touch:[overflow-wrap:break-word]'
              : deskTitle
          }
          title={link.title ?? undefined}
        >
          {link.title}
        </span>
      </>
    );
  return (
    <li data-testid={ids.linkRow} data-link-type={link.type} className={row}>
      <span
        className={
          touch
            ? 'w-20 shrink-0 text-[length:var(--text-xs)] text-ink-muted touch:sr-only'
            : 'sr-only'
        }
      >
        {linkTypeLabels[link.type]}
      </span>
      {target}
      {link.card ? <LinkCardBadge card={link.card} autoLinked={link.autoLinked} /> : null}
      {link.id === null ? (
        <span className="shrink-0 text-[length:var(--text-xs)] text-caution">unsaved</span>
      ) : null}
      <span className="ml-auto flex shrink-0">
        <button
          type="button"
          data-testid={ids.linkEdit}
          aria-label="Edit link"
          className={rowButton}
          onClick={onEdit}
        >
          ✎
        </button>
        <button
          type="button"
          data-testid={ids.linkRemove}
          aria-label="Remove link"
          className={rowButton}
          onClick={onRemove}
        >
          ✕
        </button>
      </span>
    </li>
  );
}
