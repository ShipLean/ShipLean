import { Link, useParams } from 'react-router-dom';
import { routePath } from '../../routes';
import { ritualsTestIds } from './testIds';

// What every Rituals page shows when the API answers rituals_disabled: the project has Rituals off. An admin turns it on in
// Project settings › Rituals.
export function RitualsDisabled() {
  const { key = '' } = useParams();
  return (
    <section
      data-testid={ritualsTestIds.disabled}
      className="mx-auto my-14 grid max-w-[560px] justify-items-start gap-3 rounded-lg border border-edge bg-panel p-5 touch:mx-4"
    >
      <span className="rounded-full bg-sunken px-2 text-[length:var(--text-xs)] leading-[18px] text-ink-muted">
        Rituals are off
      </span>
      <h1 className="m-0 text-lg font-semibold">{`Rituals are turned off for ${key}`}</h1>
      <p className="m-0 text-sm text-ink-muted">
        Rituals run prompts on an agent on a schedule. A project admin turns them on in Project
        settings.
      </p>
      <Link className="btn" to={routePath('projectSettings', { key, tab: 'rituals' })}>
        Open Settings
      </Link>
    </section>
  );
}
