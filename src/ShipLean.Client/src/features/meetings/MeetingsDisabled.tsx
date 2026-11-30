import { Link, useParams } from 'react-router-dom';
import { routePath } from '../../routes';
import { MEETINGS_DISABLED_MESSAGE } from './meetingsDisabledMessage';
import { meetingsTestIds } from './testIds';

// What both Meetings pages show when the API answers meetings_disabled (design/screens/meetings-off.light.png).
export function MeetingsDisabled() {
  const { key = '' } = useParams();
  return (
    <section
      data-testid={meetingsTestIds.disabled}
      className="mx-auto my-14 grid max-w-[560px] justify-items-start gap-3 rounded-lg border border-edge bg-panel p-5 touch:mx-4"
    >
      <span className="rounded-full bg-sunken px-2 text-[length:var(--text-xs)] leading-[18px] text-ink-muted">
        Meetings are off
      </span>
      <h1 className="m-0 text-lg font-semibold">{`Meetings are turned off for ${key}`}</h1>
      <p className="m-0 text-sm text-ink-muted">{MEETINGS_DISABLED_MESSAGE}</p>
      <Link className="btn" to={routePath('projectSettings', { key, tab: 'general' })}>
        Open Settings
      </Link>
    </section>
  );
}
