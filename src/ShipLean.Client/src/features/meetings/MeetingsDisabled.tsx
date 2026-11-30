import { meetingsTestIds } from './testIds';

export const MEETINGS_DISABLED_MESSAGE =
  'Meetings are turned off for this project. A project admin can turn them on in Settings.';

// What both Meetings pages show when the API answers meetings_disabled.
export function MeetingsDisabled() {
  return (
    <section data-testid={meetingsTestIds.disabled} className="p-6">
      <h1 className="page-title">Meetings are off</h1>
      <p className="text-ink-muted">{MEETINGS_DISABLED_MESSAGE}</p>
    </section>
  );
}
