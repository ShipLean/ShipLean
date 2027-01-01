import { Link } from 'react-router-dom';
import { routePath } from '../../routes';
import { findingsTestIds as ids } from './testIds';

// What the page shows when the API answers findings_disabled, laid out as Rituals and Meetings show the same case.
export function FindingsDisabled({ projectKey }: { projectKey: string }) {
  return (
    <section
      data-testid={ids.off}
      className="mx-auto my-14 grid max-w-[560px] justify-items-start gap-3 rounded-lg border border-edge bg-panel p-5 touch:mx-4"
    >
      <span className="rounded-full bg-sunken px-2 text-[length:var(--text-xs)] leading-[18px] text-ink-muted">
        Findings is off
      </span>
      <h1 className="m-0 text-lg font-semibold">Findings is turned off for this project.</h1>
      <p className="m-0 text-sm text-ink-muted">
        A project admin can turn it on in Settings › General. What was collected before it was
        turned off is kept.
      </p>
      <Link className="btn" to={routePath('projectSettings', { key: projectKey, tab: 'general' })}>
        Open Settings
      </Link>
    </section>
  );
}
