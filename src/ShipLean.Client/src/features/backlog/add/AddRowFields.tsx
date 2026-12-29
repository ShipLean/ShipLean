import { useState, type KeyboardEvent } from 'react';
import { WORK_ITEM_TYPE_IDS, type WorkItemTypeId } from '@shiplean/core/api/refs';
import { isStoryLevel, typeName } from '@shiplean/core/api/workItemTypes';
import type { ParentRefDto } from '@shiplean/core/api/workItems';
import { parseTokens } from '@shiplean/core/tokens';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import { useTouchShell } from '../../../touch/useTouchShell';
import { SegmentedChoice } from '../../settings/profile/account/SegmentedChoice';
import { TypeIcon } from '../../../components/TypeIcon';
import { FieldMenu } from '../../workItem/form/FieldMenu';
import { ParentCandidates } from '../../workItem/form/ParentCandidates';
import { parentTypesOf } from '../../workItem/form/ParentField';
import { backlogTestIds as ids } from '../testIds';
import { touchAddTypeOptions, TOUCH_ADD_HELP } from './touchAddTypes';
import { usePasteIntake } from './usePasteIntake';
import { EMPTY_DRAFT, type AddFields, type Draft } from './useAddChain';

const types = WORK_ITEM_TYPE_IDS.filter(isStoryLevel);

// The type, title, parent and estimate of an add row, with Add and Esc. The caller owns the type and parent (they stick
// between rows) and the typed text, and gets the fields on Enter. The text clears at once, so the next row can be
// typed while the write is in flight; a failed create puts it back unless something new has been typed.
export function AddRowFields({
  projectId,
  type,
  parent,
  draft,
  onDraft,
  onType,
  onParent,
  hint,
  error,
  onAdd,
  onClose,
}: {
  projectId: string;
  type: WorkItemTypeId;
  parent: ParentRefDto | null;
  draft: Draft;
  onDraft: (update: (draft: Draft) => Draft) => void;
  onType: (type: WorkItemTypeId) => void;
  onParent: (parent: ParentRefDto | null) => void;
  hint: string;
  error: string | null;
  // Resolves true when the row was made. A failed create resolves false and the text comes back.
  onAdd: (fields: AddFields) => Promise<boolean>;
  onClose: () => void;
}) {
  const { title, points } = draft;
  const [pointsError, setPointsError] = useState(false);
  const paste = usePasteIntake(type);
  const { touch } = useTouchShell();
  const tokens = useEstimateUnit(projectId) === 'tokens';

  async function add() {
    const text = title.trim();
    if (text === '') return;
    const raw = points.trim();
    const read = tokens ? parseTokens(raw) : null;
    const value = read ? (read.ok ? read.value : null) : raw === '' ? null : Number(raw);
    const bad = read ? !read.ok : value !== null && (!Number.isFinite(value) || value < 0);
    if (bad) {
      setPointsError(true);
      return;
    }
    setPointsError(false);
    const typed = { title, points };
    onDraft(() => EMPTY_DRAFT);
    const estimate = tokens ? { points: null, estimateTokens: value } : { points: value };
    if (!(await onAdd({ type, title: text, ...estimate, parent })))
      onDraft((now) => (now.title === '' && now.points === '' ? typed : now));
  }

  function onKeyDown(event: KeyboardEvent) {
    event.stopPropagation();
    if (event.key === 'Enter') {
      event.preventDefault();
      void add();
    } else if (event.key === 'Escape') onClose();
  }

  return (
    <div className="flex items-center gap-[var(--space-2)] touch:flex-wrap">
      {touch ? (
        <div className="w-36 flex-none">
          <SegmentedChoice
            label="Type"
            testId={ids.addType}
            options={touchAddTypeOptions(types)}
            selected={type}
            onPick={onType}
          />
        </div>
      ) : (
        <select
          data-testid={ids.addType}
          aria-label="Type"
          className="field"
          value={type}
          onChange={(event) => onType(event.target.value as WorkItemTypeId)}
          onKeyDown={onKeyDown}
        >
          {types.map((id) => (
            <option key={id} value={id}>
              {typeName(id)}
            </option>
          ))}
        </select>
      )}
      <input
        autoFocus
        data-testid={ids.addTitle}
        aria-label="Title"
        className="field flex-1"
        placeholder="Title, then Enter. Or paste many lines"
        value={title}
        onChange={(event) => onDraft((now) => ({ ...now, title: event.target.value }))}
        onKeyDown={onKeyDown}
        {...paste}
      />
      <FieldMenu
        buttonTestId={ids.addParent}
        buttonLabel="Parent"
        button={
          parent ? (
            <>
              <TypeIcon type={parent.type.id} />
              <span className="max-w-40 truncate">{parent.title}</span>
            </>
          ) : (
            <span className="text-ink-muted">No parent</span>
          )
        }
      >
        {(close) => (
          <ParentCandidates
            projectId={projectId}
            itemId=""
            types={parentTypesOf(type)}
            value={parent}
            onPick={(picked) => {
              onParent(picked);
              close();
            }}
          />
        )}
      </FieldMenu>
      <input
        data-testid={ids.addPoints}
        aria-label={tokens ? 'Estimate' : 'Points'}
        aria-invalid={pointsError}
        // A phone's number pad has no k or m.
        inputMode={tokens ? 'text' : 'decimal'}
        placeholder={tokens ? 'Tokens' : 'Pts'}
        className={`field text-right ${tokens ? 'w-20 aria-invalid:border-alert' : 'w-16'}`}
        value={points}
        onChange={(event) => {
          if (tokens) setPointsError(false);
          onDraft((now) => ({ ...now, points: event.target.value }));
        }}
        onKeyDown={onKeyDown}
      />
      <button
        type="button"
        data-testid={ids.addSubmit}
        className="btn-signal"
        onClick={() => void add()}
      >
        Add
      </button>
      <button type="button" data-testid={ids.addClose} className="btn-ghost" onClick={onClose}>
        {touch ? 'Close' : 'Esc'}
      </button>
      {touch ? (
        <span
          data-testid={ids.addHelp}
          className="basis-full text-[length:var(--text-xs)] text-ink-muted"
        >
          {TOUCH_ADD_HELP}
        </span>
      ) : (
        <span className="text-[length:var(--text-xs)] text-ink-muted">{hint}</span>
      )}
      {error ? (
        <span
          data-testid={ids.addError}
          role="alert"
          className="text-[length:var(--text-sm)] text-alert"
        >
          {error}
        </span>
      ) : null}
    </div>
  );
}
