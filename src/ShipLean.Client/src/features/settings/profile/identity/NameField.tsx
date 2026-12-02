import { settingsTestIds } from '../../testIds';
import { FormRow } from './FormRow';
import { nameProblem } from './model';

export function NameField({ name, onChange }: { name: string; onChange(name: string): void }) {
  const problem = nameProblem(name);
  return (
    <FormRow label="Display name" htmlFor="settings-profile-name">
      <input
        id="settings-profile-name"
        data-testid={settingsTestIds.profileName}
        className="field w-70 max-w-full touch:h-9 touch:w-full"
        value={name}
        autoComplete="name"
        onChange={(e) => onChange(e.target.value)}
      />
      {problem === null ? null : (
        <span
          data-testid={settingsTestIds.profileNameError}
          role="alert"
          className="text-[length:var(--text-xs)] text-alert"
        >
          {problem}
        </span>
      )}
      <span className="text-[length:var(--text-xs)] text-ink-muted touch:text-[length:var(--text-sm)]">
        Shown on cards, comments, history and @mentions. Your initials come from it.
      </span>
    </FormRow>
  );
}
