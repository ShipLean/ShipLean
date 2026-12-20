import { Link } from 'react-router-dom';
import { routePath } from '../../../routes';
import { useFeatureMockups } from '../../design/designQueries';
import { isDesignDisabled } from '../../design/designErrors';
import { MockupScreenImage } from '../../design/MockupScreenImage';
import { useChooseFiles } from '../drop/dropZoneContext';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { featureTestIds as ids } from '../testIds';
import { stripCounts } from './mockupStripCopy';
import { DesignMarkIcon } from '../../designReview/DesignMarkIcon';
import { designReviewTestIds } from '../../designReview/testIds';
import { useDesignOn } from './useDesignOn';
import { useDesignReviewOn } from './useDesignReviewOn';
import { useRefetchOnAttachmentChange } from './useRefetchOnAttachmentChange';

const SHOWN = 7;
const button =
  'inline-flex h-7 items-center rounded-control border border-edge px-2 text-[length:var(--text-sm)] text-ink touch:h-[var(--touch-target)]';

// The Feature's marked screens (D19): a film of the first seven in the viewer's theme, then Add and Open. It shows
// only with Design on and at least one marked file.
export function FeatureMockupsStrip({ item, projectKey }: FeatureRegionProps) {
  const on = useDesignOn(item.projectId);
  const reviewOn = useDesignReviewOn({ id: item.projectId });
  const choose = useChooseFiles();
  const mockups = useFeatureMockups(item.projectId, item.key, on);
  useRefetchOnAttachmentChange(item.projectId, item.key, item.id, on);
  if (!on || mockups.isPending || isDesignDisabled(mockups.error)) return null;
  if (mockups.isError) {
    return (
      <section data-testid={ids.mockupStrip} aria-label="Mock-ups" className="grid gap-2">
        <h2 className="text-[length:var(--text-md)] font-semibold">Mock-ups</h2>
        <p role="alert" className="text-[length:var(--text-sm)] text-alert">
          Mock-ups could not be loaded.
        </p>
      </section>
    );
  }
  const { screens } = mockups.data;
  // A page counts as a mock-up when it carries that mark; a design is listed under Designs to review, and a page can be both (D19).
  const designs = reviewOn ? mockups.data.pages.filter((page) => page.design) : [];
  const pages = mockups.data.pages.filter((page) => page.screenMockup);
  if (pages.length === 0 && screens.length === 0 && designs.length === 0) return null;
  const params = { key: projectKey, itemKey: item.key };
  const pictures = routePath('designMockup', params, { view: 'pictures' });
  const open = pages.length > 0 ? routePath('designMockup', params) : pictures;
  const more = screens.length - SHOWN;
  return (
    <>
      {designs.length > 0 ? (
        <section
          data-testid={designReviewTestIds.featureDesignStrip}
          aria-label="Designs to review"
          className="grid gap-2"
        >
          <h2 className="text-[length:var(--text-md)] font-semibold">Designs to review</h2>
          {designs.map((design) => (
            <div
              key={design.id}
              data-testid={designReviewTestIds.featureDesignEntry}
              className="flex flex-wrap items-center gap-3 rounded-md border border-edge px-3.5 py-2.5"
            >
              <span aria-hidden="true" className="text-signal">
                <DesignMarkIcon className="size-4" />
              </span>
              <span className="grid min-w-0 flex-1 touch:min-w-40">
                <span className="truncate text-[length:var(--text-md)] font-medium">
                  {design.name}
                </span>
                {design.version ? (
                  <span
                    data-testid={designReviewTestIds.featureDesignVersion}
                    className="truncate text-[length:var(--text-xs)] text-ink-muted"
                  >
                    {`v${design.version.version}`}
                    {design.version.uploadedBy ? ` · ${design.version.uploadedBy}` : ''}
                    {design.version.uploadedLabel ? `, ${design.version.uploadedLabel}` : ''}
                  </span>
                ) : null}
              </span>
              <span
                data-testid={designReviewTestIds.featureDesignComments}
                className="text-[length:var(--text-sm)] text-ink-muted"
              >
                {design.openComments === 0
                  ? 'No open comments'
                  : `${design.openComments} open ${design.openComments === 1 ? 'comment' : 'comments'}`}
              </span>
              {design.toAnswer > 0 ? (
                <>
                  <span
                    aria-hidden="true"
                    className="-mx-1 text-[length:var(--text-sm)] text-ink-muted"
                  >
                    ·
                  </span>
                  <span
                    data-testid={designReviewTestIds.featureDesignToAnswer}
                    className="text-[length:var(--text-sm)] text-caution"
                  >
                    {design.toAnswer} to answer
                  </span>
                </>
              ) : null}
              <Link
                data-testid={designReviewTestIds.featureDesignReview}
                to={routePath('designMockup', params, { file: design.name })}
                className={button}
              >
                Review
              </Link>
            </div>
          ))}
        </section>
      ) : null}
      {pages.length > 0 || screens.length > 0 ? (
        <section
          data-testid={ids.mockupStrip}
          aria-label="Mock-ups"
          className="grid grid-cols-[minmax(0,1fr)] gap-2"
        >
          <header className="flex flex-wrap items-center gap-2">
            <h2 className="text-[length:var(--text-md)] font-semibold">Mock-ups</h2>
            <span
              data-testid={ids.mockupStripCount}
              className="text-[length:var(--text-xs)] text-ink-muted"
            >
              {stripCounts(screens.length, pages.length)}
            </span>
            <span className="flex-1" />
            <button
              type="button"
              data-testid={ids.mockupStripAdd}
              className={button}
              onClick={() => choose({ screenMockup: true })}
            >
              + Add mock-ups
            </button>
            <Link data-testid={ids.mockupStripOpen} to={open} className={button}>
              Open
            </Link>
          </header>
          {screens.length > 0 ? (
            <div data-testid={ids.mockupStripFilm} className="flex h-[236px] gap-2 overflow-x-auto">
              {screens.slice(0, SHOWN).map((screen) => (
                <Link key={screen.light.id} to={pictures} className="flex-none">
                  <MockupScreenImage
                    screen={screen}
                    testId={ids.mockupStripScreen}
                    className="h-[236px] w-auto rounded-[6px] border border-edge"
                  />
                </Link>
              ))}
              {more > 0 ? (
                <Link
                  data-testid={ids.mockupStripMore}
                  to={pictures}
                  className="grid min-w-[58px] flex-none place-items-center rounded-[6px] border border-dashed border-edge text-[length:var(--text-sm)] text-ink-muted"
                >
                  +{more}
                </Link>
              ) : null}
            </div>
          ) : null}
        </section>
      ) : null}
    </>
  );
}
