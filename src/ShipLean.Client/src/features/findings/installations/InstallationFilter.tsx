import type { FindingsInstallationDto } from '@shiplean/core/api/findings';
import { useTouchShell } from '../../../touch/useTouchShell';
import { findingsTestIds as ids } from '../testIds';
import { InstallationButtons } from './InstallationButtons';
import { InstallationSelect } from './InstallationSelect';

// More than this many installations and a select takes the place of the buttons.
const MOST_BUTTONS = 6;

// Which installation the numbers are for: buttons in a band, or a select on a phone and for a long list. One installation
// needs no filter, unless it is the chosen one: then "All" is the way back.
export function InstallationFilter({
  installations,
  selected,
  onSelect,
}: {
  installations: readonly FindingsInstallationDto[];
  selected: string | null;
  onSelect: (installation: string | null) => void;
}) {
  const phone = useTouchShell().viewport === 'phone';
  if (installations.length <= 1 && selected === null) return null;
  const choice = { installations, selected, onSelect };
  if (phone) {
    return (
      <div
        data-testid={ids.installations}
        role="group"
        aria-label="Installation"
        className="grid grid-cols-[minmax(0,1fr)]"
      >
        <InstallationSelect {...choice} />
      </div>
    );
  }
  return (
    <div
      data-testid={ids.installations}
      role="group"
      aria-label="Installation"
      className="flex flex-wrap items-center gap-x-3 gap-y-2 rounded-panel border border-edge bg-panel px-3 py-[9px]"
    >
      <span>Installation</span>
      {installations.length > MOST_BUTTONS ? (
        <InstallationSelect {...choice} />
      ) : (
        <InstallationButtons {...choice} />
      )}
    </div>
  );
}
