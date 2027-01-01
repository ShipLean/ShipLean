import type { FindingsInstallationDto } from '@shiplean/core/api/findings';
import { InstallationButton } from './InstallationButton';

export function InstallationButtons({
  installations,
  selected,
  onSelect,
}: {
  installations: readonly FindingsInstallationDto[];
  selected: string | null;
  onSelect: (installation: string | null) => void;
}) {
  return (
    <>
      <InstallationButton pressed={selected === null} onPress={() => onSelect(null)}>
        All {installations.length}
      </InstallationButton>
      {installations.map((installation) => (
        <InstallationButton
          key={installation.name}
          title={installation.label}
          pressed={selected === installation.name}
          onPress={() => onSelect(installation.name)}
        >
          {installation.label}
        </InstallationButton>
      ))}
    </>
  );
}
