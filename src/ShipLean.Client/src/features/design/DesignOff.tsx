import { Link, useParams } from 'react-router-dom';
import { routePath } from '../../routes';
import { designTestIds } from './testIds';

// What both Design pages show when the API answers design_disabled.
export function DesignOff() {
  const { key = '' } = useParams();
  return (
    <section
      data-testid={designTestIds.designOff}
      className="mx-auto my-14 grid max-w-[560px] justify-items-start gap-3 rounded-lg border border-edge bg-panel p-5 touch:mx-4"
    >
      <span className="rounded-full bg-sunken px-2 text-[length:var(--text-xs)] leading-[18px] text-ink-muted">
        Design is off
      </span>
      <h1 className="m-0 text-lg font-semibold">{`Design is turned off for ${key}`}</h1>
      <p className="m-0 text-sm text-ink-muted">
        Design is turned off for this project. A project admin can turn it on in Settings.
      </p>
      <Link className="btn" to={routePath('projectSettings', { key, tab: 'general' })}>
        Open Settings
      </Link>
    </section>
  );
}
