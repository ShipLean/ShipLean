import type { ProjectDto } from '@shiplean/core/api/projects';
import { useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { routePath } from '../../../routes';
import { DesignReviewPage } from '../../designReview/DesignReviewPage';
import { useProjects } from '../../shell/useShellQueries';
import { useFeatureMockups, useMockupFrame } from '../designQueries';
import { isDesignDisabled } from '../designErrors';
import { DesignOff } from '../DesignOff';
import { MockupLabelPill } from '../MockupLabelPill';
import { PlayMark } from '../PlayMark';
import { designTestIds } from '../testIds';
import { MockupFrameView } from './MockupFrameView';
import { MockupNote } from './MockupNote';
import { MockupPictures } from './MockupPictures';
import { MockupSwitch, PICTURES } from './MockupSwitch';

// One Feature's mock-ups: a header with the label, the switch and the links, the note for the label, then the chosen
// HTML page in its sandbox or the pictures.
export function MockupViewer({ project }: { project: ProjectDto }) {
  const { itemKey = '' } = useParams();
  const [search, setSearch] = useSearchParams();
  const mockups = useFeatureMockups(project.id, itemKey);
  const data = mockups.data;
  const hasPages = data !== undefined && data.pages.length > 0;
  // One token for the page's life: switching pages reuses its base URL.
  const frame = useMockupFrame(project.id, itemKey, hasPages);
  // On a phone the review page's click-to-comment toggle sits in this header row (the page portals it in).
  const [toggleSlot, setToggleSlot] = useState<HTMLElement | null>(null);
  const reviewOn =
    useProjects().data?.find((summary) => summary.id === project.id)?.designReviewEnabled === true;

  if (isDesignDisabled(mockups.error) || isDesignDisabled(frame.error)) return <DesignOff />;
  if (data === undefined) return null;

  const itemPath = routePath('workItem', { key: project.key, itemKey: data.key });
  if (data.pages.length === 0 && data.screens.length === 0) {
    return (
      <div className="grid justify-items-start gap-3 p-4">
        <p data-testid={designTestIds.mockupNoFiles} className="m-0 text-sm text-ink-muted">
          This Feature has no screen mock-ups.
        </p>
        <Link className="btn" data-testid={designTestIds.mockupOpenItem} to={itemPath}>
          {`Open ${data.key}`}
        </Link>
      </div>
    );
  }

  const requested = search.get('file');
  const file = data.pages.find((page) => page.name === requested)?.name ?? data.pages[0]?.name;
  const onPictures =
    file === undefined || (search.get('view') === PICTURES && data.screens.length > 0);
  const value = onPictures ? PICTURES : file;
  // A design in a project with design review on opens as the review page (D21).
  const design = onPictures
    ? undefined
    : data.pages.find((page) => page.name === file && page.design);
  const reviewing = reviewOn && design !== undefined;
  const choose = (next: string) => {
    setSearch(next === PICTURES ? { view: PICTURES } : { file: next }, { replace: true });
  };

  return (
    <div
      className={
        reviewing
          ? 'flex min-h-0 flex-1 flex-col touch:fixed touch:inset-x-0 touch:top-[calc(var(--mobile-bar-height)+env(safe-area-inset-top))] touch:bottom-0 touch:bg-[var(--color-bg)]'
          : 'flex min-h-0 flex-1 flex-col'
      }
    >
      <header
        data-testid={designTestIds.mockupHeader}
        className="flex min-h-11 flex-none flex-wrap items-center gap-2 border-b border-edge bg-panel px-4 py-2 touch:px-3"
      >
        <MockupLabelPill label={data.label} testId={designTestIds.mockupLabel} />
        <span
          data-testid={designTestIds.mockupKey}
          className="font-mono text-[length:var(--text-xs)] text-ink-muted"
        >
          {data.key}
        </span>
        <b data-testid={designTestIds.mockupTitle} className="min-w-0 font-semibold">
          {data.title}
        </b>
        <span className="flex-1" />
        <MockupSwitch
          pages={data.pages.map((page) => page.name)}
          screenCount={data.screens.length}
          value={value}
          onChange={choose}
        />
        {!onPictures && frame.data && (
          <a
            className="btn touch:hidden"
            data-testid={designTestIds.mockupOpenTab}
            href={frame.data.baseUrl + encodeURIComponent(value)}
            target="_blank"
            rel="noopener"
          >
            Open in a tab
          </a>
        )}
        {reviewing && (
          <a
            className="btn touch:hidden"
            data-testid={designTestIds.mockupDownload}
            href={`/api/attachments/${encodeURIComponent(design.id)}/content`}
            download={design.name}
          >
            Download
          </a>
        )}
        {reviewing && <span ref={setToggleSlot} className="contents" />}
        {data.demo && (
          <Link
            className="btn"
            data-testid={designTestIds.mockupWatchDemo}
            to={routePath('featureDemo', { key: project.key, itemKey: data.key })}
            aria-label={`Watch demo, ${data.title}`}
          >
            <span className="text-signal">
              <PlayMark />
            </span>
            Watch demo
          </Link>
        )}
        <Link className="btn" data-testid={designTestIds.mockupOpenItem} to={itemPath}>
          {`Open ${data.key}`}
        </Link>
      </header>
      {reviewing ? (
        <DesignReviewPage
          key={value}
          projectId={project.id}
          itemKey={data.key}
          name={value}
          toggleSlot={toggleSlot}
        />
      ) : (
        <MockupNote label={data.label} itemKey={data.key} stateName={data.state.name} />
      )}
      {reviewing ? null : onPictures ? (
        <MockupPictures screens={data.screens} featureKey={data.key} />
      ) : frame.data ? (
        <MockupFrameView baseUrl={frame.data.baseUrl} name={value} />
      ) : frame.isError ? (
        <div className="flex items-center gap-3 p-4">
          <p data-testid={designTestIds.mockupFrameError} className="m-0 text-sm">
            This page can&apos;t be shown right now.
          </p>
          <button
            type="button"
            className="btn"
            data-testid={designTestIds.mockupFrameRetry}
            onClick={() => void frame.refetch()}
          >
            Retry
          </button>
        </div>
      ) : null}
    </div>
  );
}
