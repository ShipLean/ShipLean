import type { DesignSystemDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';

// Under the bar when the newest manifest can't be read but an older reading is still shown.
export function StaleNote({ design }: { design: DesignSystemDto }) {
  const { problem, source } = design;
  if (source === null || source.sha === null) return null;
  if (problem === null && design.status !== 'unreadable') return null;
  const kept = `Showing the last good copy, ${source.sha}${source.committedLabel === null ? '' : ` from ${source.committedLabel}`}.`;
  return (
    <div
      role="status"
      data-testid={designTestIds.staleNote}
      className="flex flex-none items-center gap-2.5 border-b border-edge bg-[color-mix(in_srgb,var(--color-warn)_12%,var(--color-surface))] px-4 py-2 text-[length:var(--text-sm)] touch:flex-wrap touch:px-3"
    >
      {problem === null ? (
        <span>
          <b>ShipLean can’t reach the repository.</b> {kept}
        </span>
      ) : (
        <>
          <span>
            <b>The newest manifest can’t be read.</b> {`${problem.message} ${kept}`}
          </span>
          <a
            className="btn ml-auto"
            data-testid={designTestIds.staleOpenFile}
            href={problem.fileUrl}
            target="_blank"
            rel="noreferrer"
          >
            Open the file
          </a>
        </>
      )}
    </div>
  );
}
