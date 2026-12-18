import type { DesignLogoDto, DesignRoleDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';
import { TokenPanel } from './TokenPanel';

const smallKeys = ['mark', 'mark-dark', 'mono', 'favicon'] as const;

function Tile({
  logo,
  label,
  background,
  big,
}: {
  logo: DesignLogoDto | undefined;
  label: string;
  background: string | null;
  big: boolean;
}) {
  const drawn = logo?.dataUri != null;
  return (
    <div
      data-testid={designTestIds.logoTile}
      className={`grid place-items-center gap-1 p-2 text-center ${big ? 'min-h-[74px]' : 'min-h-[64px]'}`}
      style={background === null || !drawn ? undefined : { backgroundColor: background }}
    >
      {logo?.dataUri != null ? (
        <img src={logo.dataUri} alt={label} className={`max-w-[84%] ${big ? 'h-[26px]' : 'h-7'}`} />
      ) : (
        <span className="min-w-0 break-all text-[length:var(--text-2xs)] text-ink-muted">
          {logo === undefined
            ? `No ${label.toLowerCase()} listed`
            : `${logo.path} is missing or too large to show`}
        </span>
      )}
    </div>
  );
}

// The two lockups, each on the product's background for its theme, then the other files the manifest lists.
export function LogoPanel({
  logos,
  roles,
}: {
  logos: readonly DesignLogoDto[];
  roles: readonly DesignRoleDto[];
}) {
  const find = (key: string) => logos.find((logo) => logo.key === key);
  const ground = roles.find((role) => role.role === 'background');
  const light = ground?.light ?? null;
  const dark = ground?.dark ?? null;
  const small = smallKeys.flatMap((key) => {
    const logo = find(key);
    return logo === undefined ? [] : [logo];
  });
  return (
    <TokenPanel testId={designTestIds.logo} title="Logo" right={`SVG, ${logos.length} files`}>
      <div className="grid grid-cols-2">
        <Tile logo={find('lockup-light')} label="Lockup on light" background={light} big />
        <Tile logo={find('lockup-dark')} label="Lockup on dark" background={dark} big />
      </div>
      {small.length === 0 ? null : (
        <div className="grid grid-cols-4 border-t border-edge">
          {small.map((logo) => (
            <Tile
              key={logo.key}
              logo={logo}
              label={logo.key}
              background={logo.key === 'mark-dark' ? dark : light}
              big={false}
            />
          ))}
        </div>
      )}
    </TokenPanel>
  );
}
