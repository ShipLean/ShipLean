import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import type { BacklogSectionDto } from '@shiplean/core/api/views';
import { Chip } from '../../../components/Chip';
import { routePath } from '../../../routes';
import { useSectionPreview } from '../drag/GroupDragContext';
import { itemCount } from './itemCount';
import { backlogTestIds as ids } from '../testIds';
import { SectionCapacity, SectionTotal } from './SectionCapacity';
import { SectionToggle } from './SectionToggle';
import type { SectionCollapse } from './useSectionCollapse';
import { useSectionDrop } from './useSectionDrop';

// A sprint section's header: name, Current chip, item count, its load and a link to the sprint (its backlog when
// current, its capacity otherwise). In a token project: the count and token total, and no load or capacity.
export function SectionHeader({
  section,
  projectKey,
  velocity,
  datesLabel,
  columnCount,
  action,
  collapse,
}: {
  section: BacklogSectionDto;
  projectKey: string;
  // What the forecast plans at, shown on a sprint with no capacity entered.
  velocity: number | null;
  // "20 Oct – 2 Nov", from the shared sprints; undefined until they are read.
  datesLabel: string | undefined;
  columnCount: number;
  // A button beside the title, such as "+ Add".
  action?: ReactNode;
  collapse: SectionCollapse;
}) {
  const { attach, over } = useSectionDrop(section.id);
  const preview = useSectionPreview(section);
  const sprint = section.sprint;
  if (sprint === null) return null;
  const current = sprint.status === 'current';
  return (
    <tr
      ref={attach}
      data-testid={ids.planningSection}
      data-section={section.id}
      data-over={over}
      className={`h-10 border-y border-edge bg-sunken ${over ? 'outline-2 -outline-offset-2 outline-signal' : ''}`}
    >
      <td colSpan={columnCount} className="px-2">
        <div className="flex items-center gap-2">
          <SectionToggle
            title={section.title}
            open={collapse.isOpen(section.id)}
            disabled={collapse.searching}
            onToggle={() => collapse.toggle(section.id)}
          />
          <b data-testid={ids.planningSectionTitle} className="text-[length:var(--text-md)]">
            {section.title}
          </b>
          {current ? <Chip tone="accent">Current</Chip> : null}
          {datesLabel ? (
            <span
              data-testid={ids.planningSectionDates}
              className="text-[length:var(--text-sm)] text-ink-muted"
            >
              {datesLabel}
            </span>
          ) : null}
          <span
            data-testid={ids.planningSectionCount}
            className="text-[length:var(--text-sm)] text-ink-muted"
          >
            {itemCount(section.rows.length)}
            {section.tokens != null ? <SectionTotal tokens={section.tokens} /> : null}
          </span>
          {action}
          <span className="flex-1" />
          {section.tokens != null ? null : (
            <SectionCapacity
              committed={section.points}
              capacity={section.capacity}
              velocity={velocity}
              preview={preview}
            />
          )}
          {current || section.tokens != null ? null : (
            <Link
              data-testid={ids.planningSectionCapacityLink}
              className="btn-ghost"
              to={routePath('capacity', { key: projectKey, sprintId: sprint.id })}
            >
              Capacity
            </Link>
          )}
          <Link
            data-testid={ids.planningSectionLink}
            className="btn-ghost"
            to={routePath('sprintBacklog', { key: projectKey, sprintId: sprint.id })}
          >
            Open sprint
          </Link>
        </div>
      </td>
    </tr>
  );
}
