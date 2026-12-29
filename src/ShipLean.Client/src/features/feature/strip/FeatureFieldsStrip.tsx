import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import { formatTokens } from '@shiplean/core/tokens';
import { EstimateField } from '../../../components/estimate/EstimateField';
import { routePath } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import { BoardLink } from '../../workItem/form/BoardLink';
import { FieldCell } from '../../workItem/form/FieldCell';
import { StateField } from '../../workItem/form/StateField';
import { TagsField } from '../../workItem/form/TagsField';
import { closedCount } from '../children/storiesAndBugs';
import type { FeatureRegionProps } from '../FeatureRegionProps';
import { featureTestIds as ids } from '../testIds';
import { EpicField } from './EpicField';
import { ReadOnlyCell } from './ReadOnlyCell';
import { SlugField } from './SlugField';

// Above 900px a row of cells (work-item.html .fields); at touch a two-column grid of tiles.
const stripClass = 'flex flex-wrap items-stretch border-b border-edge bg-panel px-2';
const touchStripClass =
  'flex flex-wrap items-start gap-x-4 gap-y-2 border-b border-edge bg-panel px-4 py-3 touch:grid touch:grid-cols-2 touch:items-stretch touch:gap-px touch:bg-edge touch:p-0 touch:*:min-h-[60px] touch:*:max-w-none touch:*:min-w-0 touch:*:bg-panel touch:*:px-3 touch:*:py-2';

// What is still open of the Feature, as the server worked it out; a dash when nothing is estimated.
const leftText = ({ own, childSum, left }: TokenEstimateDto) =>
  own === null && childSum === null ? '—' : `${formatTokens(left)} tokens`;

// State, Epic, the Estimate and what is Left of it (token projects only, each a whole row on a phone), Slug, Started, the
// stories-and-bugs count with a link to the Feature's task board, and Tags across the full width.
export function FeatureFieldsStrip({
  item,
  draft,
  changed,
  setField,
  projectKey,
}: FeatureRegionProps) {
  const { touch } = useTouchShell();
  const { closed, total } = closedCount(item.children);
  return (
    <div
      data-testid={ids.strip}
      aria-label="Fields"
      className={
        touch ? `${touchStripClass} touch:[&>[data-field=estimateTokens]]:col-span-2` : stripClass
      }
    >
      <StateField
        projectId={item.projectId}
        type={item.type.id}
        value={draft.state}
        changed={changed.includes('state')}
        onChange={(state) => setField({ state })}
      />
      <EpicField
        projectId={item.projectId}
        itemId={item.id}
        value={draft.parent}
        changed={changed.includes('parent')}
        onChange={(parent) => setField({ parent })}
      />
      {item.tokens ? (
        <>
          <EstimateField
            tokens={item.tokens}
            childNoun="stories"
            childCount={item.children.length}
            value={draft.estimateTokens}
            changed={changed.includes('estimateTokens')}
            onChange={(estimateTokens) => setField({ estimateTokens })}
          />
          <ReadOnlyCell
            label="Left"
            field="left"
            testId={`${ids.strip}-left`}
            className="touch:col-span-2"
          >
            {leftText(item.tokens)}
          </ReadOnlyCell>
        </>
      ) : null}
      <SlugField slug={item.slug} />
      <ReadOnlyCell label="Started" field="started" testId={ids.stripStarted}>
        {item.startedLabel ?? 'Not started'}
      </ReadOnlyCell>
      <FieldCell
        label="Stories and bugs"
        field="children"
        changed={false}
        className="touch:col-span-2"
      >
        <div className="flex items-center gap-3">
          <span data-testid={ids.stripChildrenCount} className="text-[length:var(--text-sm)]">
            {closed} of {total} closed
          </span>
          <BoardLink
            projectId={item.projectId}
            to={routePath('featureBoard', { key: projectKey, itemKey: item.key })}
            from="featureFields"
            title="Task board of this Feature"
            testId={ids.stripBoardLink}
          />
        </div>
      </FieldCell>
      <TagsField
        value={draft.tags}
        changed={changed.includes('tags')}
        onChange={(tags) => setField({ tags })}
      />
    </div>
  );
}
