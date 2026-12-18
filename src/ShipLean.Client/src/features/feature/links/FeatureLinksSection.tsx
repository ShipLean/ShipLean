import type { FeatureRegionProps } from '../FeatureRegionProps';
import { useProjects } from '../../shell/useShellQueries';
import { useLinkCards } from '../featureApi';
import { featureTestIds as ids } from '../testIds';
import { AddLink } from './add/AddLink';
import { LinksList } from './section/LinksList';
import { useRefreshDue } from './section/useRefreshDue';

// The Feature's links: work items as rows, URL cards grouped Code and Pages. They save straight away, never through the form.
export function FeatureLinksSection(props: FeatureRegionProps) {
  const { item, projectKey } = props;
  const links = useLinkCards(item.projectId, item.key, item.id);
  useRefreshDue(item.projectId, item.key, item.id, links.data);
  // D17: with Meetings off for the project, meeting links are not shown (the server omits them too).
  const meetingsOn =
    useProjects().data?.find((summary) => summary.id === item.projectId)?.meetingsEnabled !== false;
  const shown = links.data?.workItems.filter((row) => meetingsOn || !row.meeting).length;
  const count = links.data ? (shown ?? 0) + links.data.code.length + links.data.pages.length : null;
  return (
    <section
      data-testid={ids.links}
      aria-label="Links"
      className="grid grid-cols-[minmax(0,1fr)] gap-2"
    >
      <AddLink
        {...props}
        heading={
          <>
            <h2 className="text-[length:var(--text-md)] font-semibold">Links</h2>
            {count === null ? null : (
              <span
                data-testid={ids.linksCount}
                className="text-[length:var(--text-sm)] text-ink-muted"
              >
                {count}
              </span>
            )}
            <span className="text-[length:var(--text-xs)] text-ink-muted">
              Work items and URLs. Code links show live state. Links save straight away.
            </span>
          </>
        }
      />
      {links.isError ? (
        <div
          data-testid={ids.linksLoadFailed}
          role="alert"
          className="flex items-center gap-2 text-[length:var(--text-sm)] text-alert"
        >
          Links could not be loaded.
          <button
            type="button"
            data-testid={ids.linksRetry}
            className="h-7 rounded-control border border-edge px-2 text-ink"
            onClick={() => void links.refetch()}
          >
            Retry
          </button>
        </div>
      ) : null}
      {links.data ? (
        <LinksList
          cards={links.data}
          projectKey={projectKey}
          projectId={item.projectId}
          itemKey={item.key}
          meetingsOn={meetingsOn}
        />
      ) : null}
    </section>
  );
}
