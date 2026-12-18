import type { DesignRoleDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';

// One theme's swatch of a colour role, in the product's own value whatever theme the viewer has. A background role is a
// plain swatch; any other role draws "Aa" in its value on the surface it sits on. `backgroundColor` can't load a URL.
export function RoleSwatch({ role, theme }: { role: DesignRoleDto; theme: 'light' | 'dark' }) {
  const value = theme === 'light' ? role.light : role.dark;
  const surface = theme === 'light' ? role.onLight : role.onDark;
  const sample = !role.isBackground && value !== null && surface !== null;
  return (
    <span
      data-testid={theme === 'light' ? designTestIds.swatchLight : designTestIds.swatchDark}
      className="inline-flex min-w-0 items-center gap-2"
    >
      <i
        aria-hidden="true"
        className="grid h-7 w-[54px] flex-none place-items-center rounded-[6px] border border-edge text-[13px] font-bold not-italic leading-none touch:h-[28px] touch:w-full touch:max-w-[54px]"
        style={
          value === null
            ? undefined
            : role.isBackground
              ? { backgroundColor: value }
              : { backgroundColor: surface ?? undefined, color: value }
        }
      >
        {sample ? 'Aa' : ''}
        {value === null ? (
          <span className="hidden text-[length:var(--text-2xs)] font-normal text-ink-muted touch:inline">
            missing
          </span>
        ) : null}
      </i>
      <code className="min-w-0 break-all text-[length:var(--text-xs)] touch:hidden">
        {value ?? 'missing'}
      </code>
      {value === null ? <span className="hidden touch:block touch:sr-only">missing</span> : null}
    </span>
  );
}
