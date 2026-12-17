import type { ProjectDto } from '@shiplean/core/api/projects';
import { useParams, useSearchParams } from 'react-router-dom';
import { useFeatureMockups, useMockupFrame } from '../designQueries';
import { isDesignDisabled } from '../designErrors';
import { DesignOff } from '../DesignOff';
import { designTestIds } from '../testIds';
import { MockupPictures } from './MockupPictures';

// TODO: replaced by the real viewer (header with label, page and pictures switch, state note, open in tab).
// It already mints the frame token once per open and frames the page sandboxed.
export function MockupViewer({ project }: { project: ProjectDto }) {
  const { itemKey = '' } = useParams();
  const [search] = useSearchParams();
  const mockups = useFeatureMockups(project.id, itemKey);
  const data = mockups.data;
  const pageName = data ? (search.get('file') ?? data.pages[0]?.name) : undefined;
  const framed = pageName !== undefined && search.get('view') !== 'pictures';
  const frame = useMockupFrame(project.id, itemKey, framed);

  if (isDesignDisabled(mockups.error)) return <DesignOff />;
  if (data === undefined) return null;
  return (
    <div>
      <header data-testid={designTestIds.mockupHeader}>
        <span data-testid={designTestIds.mockupKey}>{data.key}</span>{' '}
        <span data-testid={designTestIds.mockupTitle}>{data.title}</span>
      </header>
      {framed ? (
        frame.data ? (
          <iframe
            sandbox="allow-scripts"
            title={pageName}
            data-testid={designTestIds.mockupFrame}
            src={frame.data.baseUrl + encodeURIComponent(pageName)}
            className="h-[70vh] w-full border border-edge"
          />
        ) : frame.isError ? (
          <p data-testid={designTestIds.mockupFrameError}>The page could not be opened.</p>
        ) : null
      ) : data.screens.length > 0 ? (
        <MockupPictures screens={data.screens} featureKey={data.key} />
      ) : (
        <p data-testid={designTestIds.mockupNoFiles}>No mock-ups on this Feature.</p>
      )}
    </div>
  );
}
