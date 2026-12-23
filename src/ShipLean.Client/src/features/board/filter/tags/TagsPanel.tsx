import { useRef, useState } from 'react';
import { postBoardTagFiltered } from '@shiplean/core/api/usageApi';
import type { Level } from '../../../../routes';
import type { BoardFilterQuery } from '../../boardApi';
import { boardTestIds as ids } from '../../testIds';
import {
  clearTags,
  hasTag,
  pickedTags,
  setTagMatch,
  toggleTag,
  toggleUntagged,
} from '../filterQuery';
import type { TagsFilterProps } from './TagsFilter';
import { tagRows } from './tagRows';
import type { TagRow } from './tagRows';

const EMPTY: Record<Level, string> = {
  features: 'No Feature on this board has a tag yet. Add tags on the Feature itself.',
  epics: 'No Epic on this board has a tag yet. Add tags on the Epic itself.',
  stories: 'No card on this board has a tag yet. Add tags on the item itself.',
};

const ROW =
  'grid min-h-7 touch:min-h-[var(--touch-target)] cursor-pointer grid-cols-[16px_minmax(0,1fr)_auto] items-center gap-2 rounded-control px-1.5 py-0.5 hover:bg-sunken';

function Row({
  label,
  checked,
  disabled = false,
  count,
  testId,
  name,
  onToggle,
}: {
  label: string;
  checked: boolean;
  disabled?: boolean;
  count: number;
  testId: string;
  name?: string;
  onToggle: () => void;
}) {
  return (
    <label
      data-testid={testId}
      data-tag={name}
      className={`${ROW}${disabled ? ' opacity-50' : ''}`}
    >
      <input
        type="checkbox"
        className="m-0 accent-[var(--color-signal)]"
        checked={checked}
        disabled={disabled}
        onChange={onToggle}
      />
      <span className="[overflow-wrap:anywhere]">{label}</span>
      <span
        data-testid={ids.tagsOptionCount}
        className="text-[length:var(--text-xs)] text-ink-muted tabular-nums"
      >
        {count}
      </span>
    </label>
  );
}

// The panel of the Tags menu: find, Any | All, No tags, the tags in the server's order, a folded group for each prefix
// before a colon, and the foot. It stands under the button on a desktop and open in the Filter sheet.
export function TagsPanel({
  projectId,
  level,
  board,
  filter,
  onChange,
  focusAfterClear,
}: Omit<TagsFilterProps, 'inSheet'> & {
  /** Clear tags disables itself, so on a desktop the focus goes to Find a tag; on touch that would open the keyboard. */
  focusAfterClear: boolean;
}) {
  const findField = useRef<HTMLInputElement>(null);
  const [find, setFind] = useState('');
  const [opened, setOpened] = useState<string[]>([]);
  const picked = pickedTags(filter);
  const all = filter.tagMatch === 'all';
  if (board.tags.length === 0 && picked === 0) {
    return (
      <div
        data-testid={ids.tagsMenu}
        role="group"
        aria-label="Tags"
        className="text-[length:var(--text-sm)] touch:text-[length:var(--text-md)]"
      >
        <p data-testid={ids.tagsEmpty} className="m-0 p-2 text-ink-muted">
          {EMPTY[level]}
        </p>
      </div>
    );
  }

  const rows = tagRows(board.tags, filter.tag ?? [], find);
  const searching = find.trim() !== '';
  const total = board.columns.reduce((sum, column) => sum + column.count, 0);
  const hidden = board.columns.reduce((sum, column) => sum + column.hiddenCount, 0);

  // The first tag or No tags turned on while nothing was picked starts a tag filter.
  function change(next: BoardFilterQuery) {
    if (picked === 0 && pickedTags(next) > 0) {
      postBoardTagFiltered(projectId, { level, from: 'menu' }).catch(() => undefined);
    }
    onChange(next);
  }

  const tagRow = (row: TagRow) => (
    <Row
      key={row.name.toLowerCase()}
      testId={ids.tagsOption}
      name={row.name}
      label={row.name}
      count={row.count}
      checked={hasTag(filter, row.name)}
      onToggle={() => change(toggleTag(filter, row.name))}
    />
  );

  return (
    <div
      data-testid={ids.tagsMenu}
      role="group"
      aria-label="Tags"
      className="flex min-h-0 min-w-0 max-h-full flex-col gap-1.5 text-[length:var(--text-sm)] touch:text-[length:var(--text-md)]"
    >
      <input
        ref={findField}
        type="search"
        data-testid={ids.tagsFind}
        className="field w-full shrink-0 touch:min-h-[var(--touch-target)]"
        placeholder="Find a tag"
        aria-label="Find a tag"
        value={find}
        onChange={(event) => setFind(event.target.value)}
      />
      <div className="flex shrink-0 items-center justify-between gap-2">
        <span className="text-ink-muted">Cards with</span>
        <span className="inline-flex overflow-hidden rounded-control border border-edge">
          {(['any', 'all'] as const).map((mode) => (
            <button
              key={mode}
              type="button"
              data-testid={ids.tagsMatch}
              data-match={mode}
              aria-pressed={all === (mode === 'all')}
              className={`h-6 touch:h-[var(--touch-target)] px-3 text-[length:var(--text-sm)] font-medium ${
                all === (mode === 'all')
                  ? 'bg-signal-soft text-ink'
                  : 'text-ink-muted hover:text-ink'
              }`}
              onClick={() => onChange(setTagMatch(filter, mode))}
            >
              {mode === 'any' ? 'Any' : 'All'}
            </button>
          ))}
        </span>
      </div>
      <div className="grid min-h-0 max-h-[236px] overflow-auto">
        {!rows.found ? (
          <p data-testid={ids.tagsEmpty} className="m-0 p-2 text-ink-muted">
            No tag on this board matches “{find.trim()}”.
          </p>
        ) : (
          <>
            {searching ? null : (
              <Row
                label="No tags"
                testId={ids.tagsUntagged}
                count={board.untaggedCount}
                checked={filter.untagged === true}
                disabled={all}
                onToggle={() => change(toggleUntagged(filter))}
              />
            )}
            {rows.loose.map(tagRow)}
            {rows.groups.map((group) => {
              const open = group.open || opened.includes(group.prefix);
              return (
                <div key={group.prefix} className="grid">
                  <button
                    type="button"
                    data-testid={ids.tagsGroup}
                    data-group={group.prefix}
                    aria-expanded={open}
                    className="flex min-h-7 touch:min-h-[var(--touch-target)] w-full cursor-pointer items-center justify-between border-0 border-t border-edge bg-transparent px-1.5 py-[7px] text-left text-[length:var(--text-sm)] font-medium text-ink-muted"
                    onClick={() =>
                      setOpened((now) =>
                        now.includes(group.prefix)
                          ? now.filter((prefix) => prefix !== group.prefix)
                          : [...now, group.prefix],
                      )
                    }
                  >
                    <span>
                      <span aria-hidden="true">{open ? '▾' : '▸'}</span> {group.prefix}: tags
                    </span>
                    <span className="text-[length:var(--text-xs)] tabular-nums">
                      {group.rows.length}
                    </span>
                  </button>
                  {open ? group.rows.map(tagRow) : null}
                </div>
              );
            })}
          </>
        )}
      </div>
      <div className="flex shrink-0 items-center justify-between gap-2 border-t border-edge pt-2 text-ink-muted">
        <span data-testid={ids.tagsCount}>
          {picked > 0
            ? `${total - hidden} of ${total} ${total === 1 ? 'card' : 'cards'}`
            : `${board.tags.length} ${board.tags.length === 1 ? 'tag' : 'tags'} on this board`}
        </span>
        <button
          type="button"
          data-testid={ids.tagsClear}
          className="btn-ghost touch:min-h-[var(--touch-target)]"
          disabled={picked === 0}
          onClick={() => {
            onChange(clearTags(filter));
            if (focusAfterClear) findField.current?.focus();
          }}
        >
          Clear tags
        </button>
      </div>
    </div>
  );
}
