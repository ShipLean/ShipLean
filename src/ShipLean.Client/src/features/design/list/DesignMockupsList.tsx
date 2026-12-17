import type { ProjectDto } from '@shiplean/core/api/projects';
import { useDesignMockups } from '../designQueries';
import { designTestIds } from '../testIds';

// TODO: replaced by the real list (toolbar, filter, rows with their film) of Design › Mock-ups.
export function DesignMockupsList({ project }: { project: ProjectDto }) {
  const mockups = useDesignMockups(project.id);
  if (mockups.data === undefined) return null;
  if (mockups.data.features.length === 0) {
    return <p data-testid={designTestIds.listEmpty}>No mock-ups yet.</p>;
  }
  return (
    <ul className="m-0 list-none p-0">
      {mockups.data.features.map((feature) => (
        <li key={feature.id} data-testid={designTestIds.listRow}>
          <span data-testid={designTestIds.listRowKey}>{feature.key}</span>{' '}
          <span data-testid={designTestIds.listRowTitle}>{feature.title}</span>
        </li>
      ))}
    </ul>
  );
}
