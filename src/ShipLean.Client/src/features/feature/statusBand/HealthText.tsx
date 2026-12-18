import type { FeatureHealth } from '@shiplean/core/api/screens';
import { healthLabel, healthTone } from './healthOptions';

// A health as the desktop shows it (shiplean.css .health): an 8px dot and the label, both in the health's colour. No
// health is "Set health" in muted text beside a hollow dot.
export function HealthText({ health }: { health: FeatureHealth | null }) {
  const tone = health === null ? 'var(--color-muted)' : healthTone[health];
  return (
    <span
      className={`inline-flex items-center gap-[5px] text-[length:var(--text-xs)] whitespace-nowrap ${
        health === null ? 'font-normal' : 'font-semibold'
      }`}
      style={{ color: tone }}
    >
      <span
        aria-hidden="true"
        className="size-2 flex-none rounded-full"
        style={health === null ? { boxShadow: `inset 0 0 0 1.5px ${tone}` } : { background: tone }}
      />
      {healthLabel(health)}
    </span>
  );
}
