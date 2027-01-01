import type { FindingsInstallationDto } from '@shiplean/core/api/findings';
import { findingsTestIds as ids } from '../testIds';

export function InstallationSelect({
  installations,
  selected,
  onSelect,
}: {
  installations: readonly FindingsInstallationDto[];
  selected: string | null;
  onSelect: (installation: string | null) => void;
}) {
  return (
    <select
      data-testid={ids.installationSelect}
      aria-label="Installation"
      className="field max-w-full min-w-0 phone:w-full touch:min-h-(--touch-target)"
      value={selected ?? ''}
      onChange={(event) => onSelect(event.target.value || null)}
    >
      <option value="">All {installations.length} installations</option>
      {installations.map((installation) => (
        <option key={installation.name} value={installation.name}>
          {installation.label}
        </option>
      ))}
    </select>
  );
}
