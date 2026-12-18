import { useEffect, useRef, useState } from 'react';
import type { FeatureHealth } from '@shiplean/core/api/screens';
import { featureTestIds as ids } from '../testIds';
import { healthLabel, healthOptions } from './healthOptions';
import { HealthText } from './HealthText';

const optionClass =
  'flex h-7 items-center gap-2 rounded-control px-2 text-left text-[length:var(--text-sm)] whitespace-nowrap text-ink hover:bg-signal-soft focus-visible:bg-signal-soft focus-visible:outline-none disabled:cursor-default disabled:bg-transparent disabled:text-ink-muted';

// Above 900px the Health control: a pill beside the state pill that opens the Health menu (feature-health-menu.light.png).
// Choosing writes the form's draft, as the touch sheet does; the form's Save sends it.
export function HealthMenu({
  health,
  onChange,
}: {
  health: FeatureHealth | null;
  onChange: (health: FeatureHealth | null) => void;
}) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLSpanElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  const menu = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!open) return undefined;
    // The chosen health takes focus, or the first option when none is set.
    const options = menu.current;
    (
      options?.querySelector<HTMLButtonElement>('[aria-checked="true"]') ??
      options?.querySelector<HTMLButtonElement>('[role="menuitemradio"]')
    )?.focus();
    const onPointer = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener('pointerdown', onPointer);
    return () => document.removeEventListener('pointerdown', onPointer);
  }, [open]);
  const pick = (value: FeatureHealth | null) => {
    onChange(value);
    setOpen(false);
    button.current?.focus();
  };
  return (
    <span
      ref={root}
      className="relative inline-flex"
      onKeyDown={(event) => {
        if (event.key === 'Escape' && open) {
          event.stopPropagation();
          setOpen(false);
          button.current?.focus();
        }
      }}
    >
      <button
        ref={button}
        type="button"
        data-testid={ids.statusHealthButton}
        data-health={health ?? ''}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={`Health: ${health === null ? 'not set' : healthLabel(health)}. Change`}
        title="Health: set by people and agents, never computed"
        className="inline-flex h-6 items-center gap-1.5 rounded-full border border-edge bg-panel pr-1.5 pl-[9px] whitespace-nowrap hover:border-[color-mix(in_srgb,var(--color-accent)_55%,var(--color-border))] focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-signal aria-expanded:border-[color-mix(in_srgb,var(--color-accent)_55%,var(--color-border))]"
        onClick={() => setOpen((was) => !was)}
      >
        <HealthText health={health} />
        <span aria-hidden="true" className="text-[length:var(--text-2xs)] text-ink-muted">
          ▾
        </span>
      </button>
      {open ? (
        <div
          ref={menu}
          data-testid={ids.statusHealthMenu}
          role="menu"
          aria-label="Health"
          className="absolute top-full -left-1.5 z-30 mt-1 grid min-w-[270px] gap-px rounded-panel border border-edge bg-panel p-1 shadow-panel"
        >
          <div className="px-2 pt-1.5 pb-0.5 text-[length:var(--text-2xs)] font-semibold tracking-[.05em] text-ink-muted uppercase">
            Health
          </div>
          {healthOptions.map((option) => (
            <button
              key={option.value}
              type="button"
              role="menuitemradio"
              aria-checked={option.value === health}
              data-testid={ids.statusHealthOption}
              data-health={option.value}
              className={optionClass}
              onClick={() => pick(option.value)}
            >
              <HealthText health={option.value} />
              {option.value === health ? (
                <span aria-hidden="true" className="ml-auto font-semibold text-signal">
                  ✓
                </span>
              ) : (
                <span className="ml-auto text-[length:var(--text-2xs)] text-ink-muted">
                  {option.hint}
                </span>
              )}
            </button>
          ))}
          <div role="separator" className="my-[3px] h-px bg-edge" />
          <button
            type="button"
            role="menuitem"
            data-testid={ids.statusHealthClear}
            disabled={health === null}
            className={optionClass}
            onClick={() => pick(null)}
          >
            Clear health
          </button>
          <p className="mt-0.5 border-t border-edge px-2 pt-1.5 pb-0.5 text-[length:var(--text-xs)] whitespace-normal text-ink-muted">
            Set by people and by agents (
            <code className="font-[family-name:var(--font-mono)]">set_status</code>), never worked
            out from the stories. Independent of State.
          </p>
        </div>
      ) : null}
    </span>
  );
}
