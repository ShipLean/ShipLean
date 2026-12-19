import { Avatar } from '../../../../components/Avatar';
import { Chip } from '../../../../components/Chip';

const initialsOf = (name: string) =>
  name
    .split(/\s+/)
    .filter((word) => word !== '')
    .slice(0, 2)
    .map((word) => word[0].toUpperCase())
    .join('');

// A person's avatar and name (text only), with an optional time label. An agent gets the agent disc.
export function Person({
  name,
  byAgent,
  label,
  authorTestId,
}: {
  name: string;
  byAgent: boolean;
  label?: string;
  authorTestId?: string;
}) {
  return (
    <span className="flex min-w-0 items-center gap-1.5 text-[length:var(--text-xs)] text-ink-muted">
      <Avatar name={name} initials={initialsOf(name)} agent={byAgent} size="lg" />
      <b
        data-testid={authorTestId}
        className="min-w-0 truncate text-[length:var(--text-sm)] text-ink"
      >
        {name}
      </b>
      {byAgent && <Chip tone="accent">Agent</Chip>}
      {label !== undefined && <span className="flex-none">{label}</span>}
    </span>
  );
}
