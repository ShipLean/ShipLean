import type { MockupLabel } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';

// The note above a mock-up says what its label means (D36).
export function MockupNote({
  label,
  itemKey,
  stateName,
}: {
  label: MockupLabel;
  itemKey: string;
  stateName: string;
}) {
  return (
    <div
      role="status"
      data-testid={designTestIds.mockupNote}
      data-label={label}
      className="flex-none border-b border-edge bg-[color-mix(in_srgb,var(--color-info)_10%,var(--color-surface))] px-4 py-2 text-[length:var(--text-sm)] touch:px-3"
    >
      {label === 'proposed' && (
        <span>
          <b>Not built yet.</b>{' '}
          {`This is a proposal attached to ${itemKey}, which is ${stateName}.`}
        </span>
      )}
      {label === 'inProgress' && (
        <span>
          <b>Being built.</b> {`${itemKey} is ${stateName}, so the app may not match this yet.`}
        </span>
      )}
      {label === 'shipped' && (
        <span>
          <b>Shipped.</b> {`This is what ${itemKey} proposed. The app may have changed since.`}
        </span>
      )}
      {label === 'dropped' && (
        <span>
          <b>Dropped.</b> {`${itemKey} was dropped, so this was never built.`}
        </span>
      )}
    </div>
  );
}
