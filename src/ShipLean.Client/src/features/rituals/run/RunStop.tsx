import { useState } from 'react';
import { Dialog } from '../../../components/Dialog';
import { agentPanelTestIds as agent } from '../../agentPanel/testIds';
import { ritualsTestIds as ids } from '../testIds';

// Stop, asked once in a dialog (a run can't be undone), then "Stopping…" in its place until the server says the run is over.
// The Stop in the dialog carries the same test id: it is the only one inside the dialog.
export function RunStop({ stopping, onStop }: { stopping: boolean; onStop: () => void }) {
  const [asking, setAsking] = useState(false);
  if (stopping) {
    return (
      <span data-testid={agent.stopping} className="text-[length:var(--text-xs)] text-ink-muted">
        Stopping…
      </span>
    );
  }
  return (
    <>
      <button
        type="button"
        data-testid={ids.runStop}
        className="btn"
        onClick={() => setAsking(true)}
      >
        Stop
      </button>
      {asking ? (
        <Dialog
          title="Stop this run?"
          onClose={() => setAsking(false)}
          footer={
            <button
              type="button"
              data-testid={ids.runStop}
              className="btn-danger-ghost ml-auto"
              onClick={() => {
                setAsking(false);
                onStop();
              }}
            >
              Stop
            </button>
          }
        >
          <p className="m-0 text-ink-muted">
            The agent is told to stop and the run ends as Canceled. It can take a moment to confirm.
          </p>
        </Dialog>
      ) : null}
    </>
  );
}
