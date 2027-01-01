import type { FindingsViewDto } from '@shiplean/core/api/findings';
import { AgentsPanel } from './agents/AgentsPanel';
import { FindingsEmpty } from './FindingsEmpty';
import { InstallationFilter } from './installations/InstallationFilter';
import { NamesPanel } from './names/NamesPanel';

// Under the header: the installation filter, the names and the agents, or how to start when nothing has arrived.
export function FindingsContent({
  view,
  installation,
  onInstallation,
}: {
  view: FindingsViewDto;
  installation: string | null;
  onInstallation: (installation: string | null) => void;
}) {
  if (view.empty) return <FindingsEmpty appName={view.appName} />;
  return (
    <div className="grid grid-cols-[minmax(0,1fr)] gap-3 p-3">
      <InstallationFilter
        installations={view.installations}
        selected={installation}
        onSelect={onInstallation}
      />
      <NamesPanel names={view.names} note={view.namesNote} />
      {view.agents === null ? null : <AgentsPanel agents={view.agents} />}
    </div>
  );
}
