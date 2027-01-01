import type { CardFieldDto } from '@shiplean/core/api/views';
import { boardTestIds as ids } from '../testIds';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';

// The extra fields the board's card settings add; an empty one reads as a dash (the server only sends it when the
// settings ask for empty fields). While sprints are off the sprint is left out.
export function CardExtraFields({ fields }: { fields: CardFieldDto[] }) {
  // Only a card with a sprint to show reads the project's setting.
  return fields.some((field) => field.fieldId === 'sprint') ? (
    <WithSprintSetting fields={fields} />
  ) : (
    <FieldList fields={fields} />
  );
}

function WithSprintSetting({ fields }: { fields: CardFieldDto[] }) {
  const sprintsOn = useSprintsEnabled();
  return (
    <FieldList fields={sprintsOn ? fields : fields.filter((field) => field.fieldId !== 'sprint')} />
  );
}

function FieldList({ fields }: { fields: CardFieldDto[] }) {
  if (fields.length === 0) return null;
  return (
    <dl className="m-0 grid grid-cols-[auto_1fr] gap-x-2 text-[length:var(--text-xs)] text-ink-muted">
      {fields.map((field) => (
        <div
          key={field.fieldId}
          data-testid={ids.cardExtra}
          data-field={field.fieldId}
          className="contents"
        >
          <dt>{field.label}</dt>
          <dd className="m-0 truncate text-ink">{field.text ?? '—'}</dd>
        </div>
      ))}
    </dl>
  );
}
