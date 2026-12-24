import type { CardFieldSettingJson } from '@shiplean/core/api/persisted';
import { postBoardTagsDisplayed } from '@shiplean/core/api/usageApi';
import { ActionSheetRowFace, actionSheetRowClass } from '../../../touch/ActionSheet';
import type { Level } from '../../../routes';
import { useTagDisplay } from '../lanes/boardPreferences';
import { boardTestIds as ids } from '../testIds';

const COMPACT_REASON = 'Compact cards don’t show tags. Switch to Full cards.';

// The Display tags checkbox: whether this user sees tags on the board's Full cards, remembered per board. Until it is
// used it is ticked when any card type shows tags, and each card keeps following its own type's setting. On Compact cards
// it is disabled and keeps its tick. In the touch More sheet (`inSheet`) it is a row that keeps the sheet open.
export function TagsSwitch({
  projectId,
  boardId,
  level,
  cardFields,
  compact,
  inSheet = false,
}: {
  projectId: string;
  boardId: string;
  level: Level;
  cardFields: Pick<CardFieldSettingJson, 'showTags'>[];
  compact: boolean;
  inSheet?: boolean;
}) {
  const display = useTagDisplay(boardId);
  const checked = display.shown ?? cardFields.some((field) => field.showTags);
  const change = (next: boolean) => {
    display.setShown(next);
    postBoardTagsDisplayed(projectId, { level, shown: next }).catch(() => undefined);
  };
  return (
    <label
      title={compact ? COMPACT_REASON : undefined}
      className={
        inSheet
          ? `${actionSheetRowClass} flex-row-reverse gap-3 ${compact ? 'text-ink-muted' : 'text-ink'}`
          : `inline-flex items-center gap-1.5 ${compact ? 'text-ink-muted opacity-60' : 'text-ink'}`
      }
    >
      <input
        type="checkbox"
        className={`accent-[var(--color-signal)]${inSheet ? ' size-5' : ''}`}
        data-testid={ids.displayTags}
        checked={checked}
        disabled={compact}
        onChange={(event) => change(event.target.checked)}
      />
      {inSheet ? (
        <span className="flex min-w-0 flex-1">
          <ActionSheetRowFace
            face={{ label: 'Display tags', hint: compact ? COMPACT_REASON : undefined }}
          />
        </span>
      ) : (
        'Display tags'
      )}
    </label>
  );
}
