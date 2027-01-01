import { findingsTestIds as ids } from './testIds';

// Findings is on and no event has ever arrived.
export function FindingsEmpty({ appName }: { appName: string }) {
  return (
    <section
      data-testid={ids.empty}
      className="m-3 rounded-panel border border-edge bg-panel px-5 py-7"
    >
      <h2 className="m-0 text-[length:var(--text-md)] font-semibold [overflow-wrap:anywhere]">
        Nothing has arrived from {appName} yet
      </h2>
      <p className="mt-1.5 mb-0 text-ink-muted">
        Counts show up here a few seconds after the app sends its first ones. To add tracking to the
        app, ask your coding agent to read <code>findings_guide</code>.
      </p>
    </section>
  );
}
