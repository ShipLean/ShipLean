import type { RevisionDto } from '@shiplean/core/api/workItems';
import { Avatar } from '../../../components/Avatar';
import { useTouchShell } from '../../../touch/useTouchShell';
import { workItemTestIds as ids } from '../testIds';
import { railEntryClass } from './railEntry';
import { RevisionChange } from './RevisionChange';

// One revision: who (an agent's change reads "<person> via <agent>", a webhook's names the pull or merge request), when
// (the label comes from the server), the Jira or webhook mark, and the fields it changed.
export function RevisionItem({ revision }: { revision: RevisionDto }) {
  const { touch } = useTouchShell();
  const who = revision.changedBy?.name ?? revision.webhook ?? 'Jira import';
  return (
    <li
      data-testid={ids.revision}
      data-rev={revision.rev}
      className={touch ? railEntryClass.touch : railEntryClass.desktop}
    >
      <span
        data-testid={ids.revisionNumber}
        title={`Revision ${revision.rev}`}
        className={
          touch
            ? 'grid size-5.5 place-items-center rounded-full border border-edge bg-panel text-[length:var(--text-2xs)] text-ink-muted'
            : 'absolute top-0 left-0 grid h-5 w-[21px] place-items-center rounded-[var(--radius-xs)] border border-edge bg-panel font-mono text-[length:var(--text-2xs)] leading-none font-semibold text-ink-muted'
        }
      >
        {revision.rev}
      </span>
      <div
        className={
          touch ? 'grid grid-cols-[minmax(0,1fr)] gap-1' : 'grid grid-cols-[minmax(0,1fr)] gap-0.5'
        }
      >
        <div className="flex min-h-5 flex-wrap items-center gap-1.5 text-[length:var(--text-sm)]">
          <Avatar {...(revision.changedBy ?? {})} />
          <b data-testid={ids.revisionWho} className="font-medium [overflow-wrap:anywhere]">
            {revision.agentName ? `${who} via ${revision.agentName}` : who}
          </b>
          <span
            data-testid={ids.revisionWhen}
            className="text-[length:var(--text-xs)] text-ink-muted"
          >
            {revision.changedAtLabel}
          </span>
          {revision.origin === 'jira' ? (
            <span
              data-testid={ids.revisionFromJira}
              className="rounded-control border border-edge px-1 text-[length:var(--text-2xs)] text-ink-muted"
            >
              from Jira
            </span>
          ) : null}
          {revision.origin === 'webhook' ? (
            <span
              data-testid={ids.revisionWebhook}
              className="rounded-control border border-edge px-1 text-[length:var(--text-2xs)] text-ink-muted"
            >
              webhook
            </span>
          ) : null}
        </div>
        <ul
          className={
            touch
              ? 'm-0 grid grid-cols-[minmax(0,1fr)] list-none gap-0.5 p-0'
              : 'm-0 grid grid-cols-[minmax(0,1fr)] list-none gap-px p-0 text-[length:var(--text-xs)]'
          }
        >
          {revision.changes.map((change) => (
            <RevisionChange key={change.field} change={change} />
          ))}
        </ul>
      </div>
    </li>
  );
}
