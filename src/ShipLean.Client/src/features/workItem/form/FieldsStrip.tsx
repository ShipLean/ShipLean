import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { EstimateField } from '../../../components/estimate/EstimateField';
import { routePath } from '../../../routes';
import { useTouchShell } from '../../../touch/useTouchShell';
import { writeFilter } from '../../board/filter/filterAddress';
import { workItemTestIds as ids } from '../testIds';
import { AssigneeField } from './AssigneeField';
import { BoardLink } from './BoardLink';
import type { Draft, DraftField } from './draft';
import { FieldCell } from './FieldCell';
import { ParentField } from './ParentField';
import { PointsField } from './PointsField';
import { PriorityField } from './PriorityField';
import { SprintField } from './SprintField';
import { StateField } from './StateField';
import { TagsField } from './TagsField';
import { isStoryLevel } from '@shiplean/core/api/workItemTypes';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';

// Above 900px a row of cells (work-item.html .fields); at touch a two-column grid of tiles, packed so an Epic's Features
// tile fills the space beside Story points (an Epic has no Sprint).
const stripClass = 'flex flex-wrap items-stretch border-b border-edge bg-panel px-2';
const touchStripClass =
  'flex flex-wrap items-start gap-x-4 gap-y-2 border-b border-edge bg-panel px-4 py-3 touch:grid touch:grid-flow-dense touch:grid-cols-2 touch:items-stretch touch:gap-px touch:bg-edge touch:p-0 touch:*:min-h-[60px] touch:*:max-w-none touch:*:min-w-0 touch:*:bg-panel touch:*:px-3 touch:*:py-2';

// In a token project the Estimate, the Sprint and an Epic's Features each take a whole row, so no half row is left empty.
const touchTokenClass =
  'touch:[&>[data-field=estimateTokens]]:col-span-2 touch:[&>[data-field=sprint]]:col-span-2 touch:[&>[data-field=features]]:col-span-2';

// With no Sprint tile beside it, Story points takes a whole row. An Epic's stays beside its Features tile.
const touchNoSprintClass = 'touch:[&>[data-field=points]]:col-span-2';

// State, Assignee, Sprint, Story points (the Estimate in a token project), Priority, Parent and Tags across the full width. At 900px and below they are
// always open as a two-column grid of tiles (SHIP-714 D5); Priority, Parent and Tags take a whole row. An Epic also has
// Features, a link to the Features board filtered to it.
export function FieldsStrip({
  item,
  projectKey,
  draft,
  changed,
  onChange,
}: {
  item: WorkItemDto;
  projectKey: string;
  draft: Draft;
  changed: readonly DraftField[];
  onChange: (patch: Partial<Draft>) => void;
}) {
  const { touch } = useTouchShell();
  const isChanged = (field: DraftField) => changed.includes(field);
  const tokens = item.tokens;
  const sprintsOn = useSprintsEnabled();
  const widePoints = !sprintsOn && item.type.id !== 'epic';
  return (
    <div
      data-testid={ids.fields}
      aria-label="Fields"
      className={
        touch
          ? `${touchStripClass} ${tokens ? touchTokenClass : ''} ${widePoints ? touchNoSprintClass : ''}`
          : stripClass
      }
    >
      <StateField
        projectId={item.projectId}
        type={item.type.id}
        value={draft.state}
        changed={isChanged('state')}
        onChange={(state) => onChange({ state })}
      />
      <AssigneeField
        projectId={item.projectId}
        value={draft.assignee}
        changed={isChanged('assignee')}
        onChange={(assignee) => onChange({ assignee })}
      />
      {sprintsOn && (isStoryLevel(item.type.id) || item.type.id === 'task') ? (
        <SprintField
          projectId={item.projectId}
          value={draft.sprint}
          changed={isChanged('sprint')}
          onChange={(sprint) => onChange({ sprint })}
        />
      ) : null}
      {item.type.id === 'bau' ? null : (
        <>
          {tokens ? (
            <EstimateField
              tokens={tokens}
              childNoun={item.type.id === 'epic' ? 'items' : 'tasks'}
              childCount={item.children.length}
              value={draft.estimateTokens}
              changed={isChanged('estimateTokens')}
              onChange={(estimateTokens) => onChange({ estimateTokens })}
            />
          ) : (
            <PointsField
              value={draft.points}
              changed={isChanged('points')}
              onChange={(points) => onChange({ points })}
            />
          )}
          <PriorityField
            value={draft.priority}
            changed={isChanged('priority')}
            onChange={(priority) => onChange({ priority })}
          />
        </>
      )}
      <ParentField
        projectId={item.projectId}
        itemId={item.id}
        type={item.type.id}
        value={draft.parent}
        changed={isChanged('parent')}
        onChange={(parent) => onChange({ parent })}
      />
      {item.type.id === 'epic' ? (
        <FieldCell label="Features" field="features" changed={false}>
          <BoardLink
            projectId={item.projectId}
            to={`${routePath('featuresBoard', { key: projectKey })}?${writeFilter(new URLSearchParams(), { epic: item.id })}`}
            from="epicFields"
            title="Features board, filtered to this Epic"
            testId={ids.featuresBoardLink}
          />
        </FieldCell>
      ) : null}
      <TagsField
        value={draft.tags}
        changed={isChanged('tags')}
        onChange={(tags) => onChange({ tags })}
      />
    </div>
  );
}
