import { useTouchShell } from '../touch/useTouchShell';
import { componentTestIds } from './testIds';

/** The shape of a persisted `UserRef` (`src/api/refs.ts`), so `<Avatar {...user} />` works. */
export interface AvatarProps {
  name?: string;
  /** Null or empty means no person: a dashed outline (for example an unassigned card). */
  initials?: string | null;
  /** Lowercase #rrggbb identity colour; it stays the same in both themes. */
  avatarColour?: string | null;
  /** Shown over the colour; the colour stays behind it while it loads. */
  photoUrl?: string | null;
  size?: 'md' | 'lg' | 'sm';
  /** An agent, not a person: "AI" on a light grey disc with a border (decisions.html .av.agent). At 900px and below it
   * stays the dark "AI" disc the phone has always shown. */
  agent?: boolean;
}

const pixels = { sm: 16, md: 20, lg: 22 } as const;

export function Avatar({
  name,
  initials,
  avatarColour,
  photoUrl,
  size = 'md',
  agent = false,
}: AvatarProps) {
  const { touch } = useTouchShell();
  if (agent && touch) {
    return <Avatar name={name} initials="AI" size={size === 'sm' ? 'md' : size} />;
  }
  if (agent) {
    const px = pixels[size];
    return (
      <span
        data-testid={componentTestIds.avatar}
        data-variant="agent"
        title={name}
        className={`relative inline-grid flex-none place-items-center overflow-hidden rounded-full border border-edge bg-sunken leading-none font-semibold text-ink ${size === 'sm' ? 'text-[7px]' : 'text-[9px]'}`}
        style={{ width: px, height: px }}
      >
        AI
      </span>
    );
  }
  const person = Boolean(initials);
  const px = pixels[size];
  return (
    <span
      data-testid={componentTestIds.avatar}
      data-variant={person ? 'person' : 'none'}
      title={name}
      className="relative inline-grid flex-none place-items-center overflow-hidden rounded-full text-[9px] leading-none font-semibold text-signal-ink"
      style={{
        width: px,
        height: px,
        ...(person
          ? { background: avatarColour ?? 'var(--color-muted)' }
          : { background: 'transparent', border: '1px dashed var(--color-border)' }),
      }}
    >
      {person ? initials : null}
      {person && photoUrl ? (
        <img
          data-testid={componentTestIds.avatarPhoto}
          src={photoUrl}
          alt=""
          className="absolute inset-0 size-full object-cover"
        />
      ) : null}
    </span>
  );
}
