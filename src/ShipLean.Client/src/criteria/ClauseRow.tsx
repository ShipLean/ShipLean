import { useId } from 'react';
import type { CriteriaValidationError } from '@shiplean/core/api/criteria';
import type {
  CriteriaClause,
  CriteriaMatch,
  CriteriaOp,
  FieldId,
} from '@shiplean/core/api/persisted';
import { criteriaTestIds } from '../features/criteria/testIds';
import { clauseText, opLabel } from './clauseText';
import { ClauseValue } from './ClauseValue';
import { defaultValue } from './defaultClause';
import { criteriaField } from './fieldDefinition';
import type { PickLists } from './valueOptions';

/** One `field · operator · value` row with its lead word (Where / AND / OR), a remove button and the errors found on it. */
export function ClauseRow({
  index,
  clause,
  match,
  fields,
  unlistedName,
  note,
  lists,
  errors,
  onChange,
  onRemove,
  layout,
}: {
  index: number;
  clause: CriteriaClause;
  match: CriteriaMatch;
  fields: readonly FieldId[];
  /** What the clause's field is called when it is not one of `fields`. */
  unlistedName: string;
  /** Said on a line of its own under the row, about the clause's field. */
  note?: string;
  lists: PickLists;
  errors: readonly CriteriaValidationError[];
  onChange: (clause: CriteriaClause) => void;
  onRemove: () => void;
  layout?: 'sheet';
}) {
  const sheet = layout === 'sheet';
  const field = criteriaField(clause.field);
  const errorId = useId();
  const errorIds = errors.map((_, i) => `${errorId}-${i}`);
  const noteId = `${errorId}-note`;
  const marksFor = (...codes: string[]) => {
    const mine = errors
      .map((e, i) => ({ code: e.code, id: errorIds[i] }))
      .filter((e) => codes.includes(e.code));
    return {
      'aria-invalid': mine.length > 0,
      'aria-describedby': mine.length > 0 ? mine.map((e) => e.id).join(' ') : undefined,
    };
  };
  const valueErrors = errors
    .map((e, i) => ({ code: e.code, id: errorIds[i] }))
    .filter((e) => e.code !== 'unknownField' && e.code !== 'operatorNotAllowed');
  const lead = index === 0 ? 'Where' : match === 'all' ? 'AND' : 'OR';

  const changeField = (id: string) => {
    const next = criteriaField(id);
    if (!next) return;
    const op = next.ops[0];
    onChange({ field: next.id, op, value: defaultValue(next, op, lists) });
  };
  const changeOp = (op: CriteriaOp) => {
    if (field) onChange({ ...clause, op, value: defaultValue(field, op, lists) });
  };

  return (
    <div
      data-testid={criteriaTestIds.clause}
      data-invalid={errors.length > 0}
      className={sheet ? 'rounded-control border border-edge p-2' : undefined}
    >
      <div
        className={
          sheet
            ? 'grid grid-cols-[minmax(0,1fr)_7rem_var(--touch-target)] items-center gap-1.5'
            : 'grid grid-cols-[3rem_10rem_8rem_minmax(0,1fr)_1.5rem] items-center gap-1.5 touch:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_var(--touch-target)]'
        }
      >
        <span className="text-[length:var(--text-xs)] font-medium text-ink-muted touch:col-span-3">
          {lead}
        </span>
        <select
          data-testid={criteriaTestIds.field}
          className="field touch:min-h-[var(--touch-target)]"
          aria-label="Field"
          {...marksFor('unknownField')}
          aria-describedby={
            [note ? noteId : null, marksFor('unknownField')['aria-describedby']]
              .filter(Boolean)
              .join(' ') || undefined
          }
          value={clause.field}
          onChange={(event) => changeField(event.target.value)}
        >
          {!fields.some((f) => f === clause.field) ? (
            <option value={clause.field}>{unlistedName}</option>
          ) : null}
          {fields.map((id) => (
            <option key={id} value={id}>
              {criteriaField(id)?.label ?? id}
            </option>
          ))}
        </select>
        <select
          data-testid={criteriaTestIds.op}
          className={`field touch:min-h-[var(--touch-target)] ${sheet ? '' : 'touch:col-span-2'}`}
          aria-label="Operator"
          {...marksFor('operatorNotAllowed')}
          value={clause.op}
          onChange={(event) => changeOp(event.target.value as CriteriaOp)}
        >
          {!field?.ops.includes(clause.op) ? (
            <option value={clause.op}>{opLabel(clause.op, field?.kind ?? 'text')}</option>
          ) : null}
          {(field?.ops ?? []).map((op) => (
            <option key={op} value={op}>
              {opLabel(op, field?.kind ?? 'text')}
            </option>
          ))}
        </select>
        <div className={`min-w-0 ${sheet ? 'col-span-3 row-start-3' : 'touch:col-span-1'}`}>
          {field ? (
            <ClauseValue
              clause={clause}
              field={field}
              lists={lists}
              invalid={valueErrors.length > 0}
              describedBy={
                valueErrors.length > 0 ? valueErrors.map((e) => e.id).join(' ') : undefined
              }
              onChange={(value) => onChange({ ...clause, value })}
            />
          ) : null}
        </div>
        <button
          type="button"
          data-testid={criteriaTestIds.remove}
          aria-label={`Remove clause ${index + 1}: ${clauseText(clause, lists)}`}
          className={`${sheet ? 'col-start-3 row-start-2 ' : ''}h-6 w-6 rounded-sm text-ink-muted hover:bg-sunken hover:text-ink touch:h-[var(--touch-target)] touch:w-[var(--touch-target)]`}
          onClick={onRemove}
        >
          ✕
        </button>
      </div>
      {note ? (
        <p
          id={noteId}
          data-testid={criteriaTestIds.hiddenNote}
          className="mt-1 ml-[3.375rem] touch:ml-0 text-[length:var(--text-xs)] text-caution"
        >
          {note}
        </p>
      ) : null}
      {errors.map((error, i) => (
        <p
          key={error.message}
          id={errorIds[i]}
          role="alert"
          data-testid={criteriaTestIds.error}
          className="mt-1 ml-[3.375rem] touch:ml-0 text-[length:var(--text-xs)] text-alert"
        >
          {error.message}
        </p>
      ))}
    </div>
  );
}
