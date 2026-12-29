import type { UserRef } from '@shiplean/core/api/refs';
import type { FeatureBoardViewDto } from '@shiplean/core/api/views';
import { TaskboardGrid } from '../taskboard/grid/TaskboardGrid';
import { TaskboardPhoneGrid } from '../taskboard/grid/phone/TaskboardPhoneGrid';
import { useTouchShell } from '../../touch/useTouchShell';
import type { TaskboardGrouping } from '../taskboard/taskboardApi';
import type { TaskboardScope } from '../taskboard/taskboardScope';
import { featureBoardLayout, sectionDomId } from './featureBoardLayout';
import { FeatureSectionHeader } from './FeatureSectionHeader';
import { featureBoardTestIds as ids } from './testIds';

/**
 * The board's grids. A leaf Feature, or the People view of any tree, is one grid; a parent Feature grouped by Stories gets one
 * grid per Feature in its tree, each under a header that collapses it. All sit in the page's one drag context.
 */
export function FeatureBoardSections({
  projectKey,
  projectId,
  scope,
  view,
  grouping,
  faces,
  me,
  closedSections,
  onToggleSection,
  isCollapsed,
  onToggle,
  onSetState,
}: {
  projectKey: string;
  projectId: string;
  scope: TaskboardScope;
  view: FeatureBoardViewDto;
  grouping: TaskboardGrouping;
  faces: ReadonlySet<string>;
  me: UserRef | undefined;
  closedSections: ReadonlySet<string>;
  onToggleSection: (sectionId: string) => void;
  isCollapsed: (rowId: string, completed: boolean) => boolean;
  onToggle: (rowId: string, completed: boolean) => void;
  onSetState: (parentId: string, key: string, revision: number, stateId: string) => void;
}) {
  const { touch } = useTouchShell();
  const grid = (rows: FeatureBoardViewDto['rows'], label: string) => (
    <TaskboardGrid
      projectKey={projectKey}
      projectId={projectId}
      scope={scope}
      view={view}
      rows={rows}
      grouping={grouping}
      faces={faces}
      me={me}
      isCollapsed={isCollapsed}
      onToggle={onToggle}
      onSetState={onSetState}
      label={label}
    />
  );
  const layout = featureBoardLayout(view);
  const boardName = `Feature board: ${view.header.key} ${view.header.title}`;
  if (grouping === 'people' || layout.length === 0) return grid(view.rows, boardName);
  if (touch) {
    // One pager holds every section: each page starts each Feature's lanes with its band (SHIP-722).
    return (
      <TaskboardPhoneGrid
        projectKey={projectKey}
        projectId={projectId}
        scope={scope}
        view={view}
        sections={layout.map(({ section, rows, direct }) => ({
          id: section.id,
          band: (
            <FeatureSectionHeader
              band
              projectKey={projectKey}
              section={section}
              direct={direct}
              collapsed={closedSections.has(section.id)}
              onToggle={() => onToggleSection(section.id)}
            />
          ),
          closed: closedSections.has(section.id),
          rows,
          empty: (
            <p
              data-testid={ids.sectionEmpty}
              className="m-0 px-2 text-[length:var(--text-sm)] text-ink-muted"
            >
              No stories or bugs yet.
            </p>
          ),
        }))}
        grouping={grouping}
        faces={faces}
        me={me}
        isCollapsed={isCollapsed}
        onToggle={onToggle}
        onSetState={onSetState}
        label={boardName}
      />
    );
  }
  return (
    <>
      {layout.map(({ section, rows, direct, empty }) => {
        const closed = closedSections.has(section.id);
        const name = direct ? `Directly under ${section.key}` : `${section.key} ${section.title}`;
        const bodyId = `${sectionDomId(section.id)}-body`;
        return (
          <section
            key={section.id}
            id={sectionDomId(section.id)}
            data-testid={ids.section}
            data-section={section.key}
            aria-label={name}
            className="scroll-mt-[var(--sticky-bar-height,0px)] border-t border-edge first:border-t-0"
          >
            <FeatureSectionHeader
              projectKey={projectKey}
              section={section}
              direct={direct}
              collapsed={closed}
              controls={closed ? undefined : bodyId}
              onToggle={() => onToggleSection(section.id)}
            />
            {closed ? null : empty ? (
              <p
                id={bodyId}
                data-testid={ids.sectionEmpty}
                className="m-0 bg-panel py-2 pr-4 text-[length:var(--text-sm)] text-ink-muted"
                style={{
                  paddingLeft: `calc(var(--space-4) + 28px + ${Math.max(section.depth - 1, 0) * 22}px)`,
                }}
              >
                No stories or bugs yet.
              </p>
            ) : (
              <div id={bodyId}>{grid(rows, `${boardName} / ${name}`)}</div>
            )}
          </section>
        );
      })}
    </>
  );
}
