import type { DesignRoleDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';
import { RoleSwatch } from './RoleSwatch';
import { TokenPanel } from './TokenPanel';

const cols =
  'grid grid-cols-[minmax(0,1.5fr)_minmax(0,1.1fr)_minmax(0,1.1fr)_minmax(0,1.1fr)_minmax(0,1fr)] touch:grid-cols-[minmax(0,1fr)_72px_72px]';

const ratio = (n: number | null) => (n === null ? '–' : n.toFixed(1));

function Contrast({ role }: { role: DesignRoleDto }) {
  if (role.contrastLight === null && role.contrastDark === null)
    return (
      <span data-testid={designTestIds.contrast} className="text-ink-muted">
        –
      </span>
    );
  const text = `${ratio(role.contrastLight)} · ${ratio(role.contrastDark)}`;
  return (
    <span data-testid={designTestIds.contrast} className="whitespace-nowrap tabular-nums">
      {role.passes === false ? (
        <>
          <b aria-hidden="true" className="text-alert">
            ✕{' '}
          </b>
          <span className="sr-only">Fails. Needs {role.needs ?? 4.5}:1. </span>
        </>
      ) : role.passes === true ? (
        <>
          <b aria-hidden="true" className="text-good">
            ✓{' '}
          </b>
          <span className="sr-only">Passes. </span>
        </>
      ) : null}
      {text}
    </span>
  );
}

// The repository's colour roles, light and dark side by side.
export function ColourRoles({ roles }: { roles: readonly DesignRoleDto[] }) {
  return (
    <TokenPanel
      testId={designTestIds.palette}
      title="Colour roles"
      note="Light and dark side by side"
      right={
        <span className="touch:hidden">
          Contrast is the lowest over the surfaces it is checked on
        </span>
      }
    >
      <div
        className={`${cols} border-b border-edge px-3 py-2 text-[length:var(--text-xs)] text-ink-muted touch:hidden`}
      >
        <span>Role</span>
        <span>Repo’s token</span>
        <span>Light</span>
        <span>Dark</span>
        <span>Contrast L · D</span>
      </div>
      <ul className="m-0 list-none p-0">
        {roles.map((role) => (
          <li
            key={role.role}
            data-testid={designTestIds.roleRow}
            className={`${cols} items-center gap-x-2 border-b border-edge px-3 py-1 last:border-b-0 touch:gap-x-3`}
          >
            <span className="min-w-0">
              <span className="block text-[length:var(--text-sm)] font-semibold">
                {role.role}
                {role.optional ? (
                  <span className="ml-1.5 inline-flex h-4 items-center rounded-full bg-sunken px-1.5 align-middle text-[length:var(--text-2xs)] font-medium">
                    optional
                  </span>
                ) : null}
              </span>
              <span className="block text-[length:var(--text-xs)] text-ink-muted">
                {role.description}
              </span>
            </span>
            <code className="min-w-0 break-all text-[length:var(--text-sm)] touch:hidden">
              {role.token}
            </code>
            <RoleSwatch role={role} theme="light" />
            <RoleSwatch role={role} theme="dark" />
            <span className="text-[length:var(--text-xs)] touch:hidden">
              <Contrast role={role} />
            </span>
          </li>
        ))}
      </ul>
    </TokenPanel>
  );
}
