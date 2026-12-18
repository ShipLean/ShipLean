import type { DesignRoleDto, DesignSystemDetailDto } from '@shiplean/core/api/design';
import { isDarkTheme } from '../viewer/pictures/isDarkTheme';
import { designTestIds } from '../testIds';

const paletteRoles = [
  'background',
  'card',
  'border',
  'muted-foreground',
  'foreground',
  'primary',
  'accent',
  'destructive',
  'success',
  'warning',
];

const valueIn = (role: DesignRoleDto | undefined, dark: boolean) =>
  (dark ? role?.dark : role?.light) ?? null;

// The product's logo on its own background colour, the look sentence and the palette strip, in the viewer's theme.
export function LookPanel({ system }: { system: DesignSystemDetailDto }) {
  const dark = isDarkTheme();
  const dataUri = (key: string) => system.logos.find((logo) => logo.key === key)?.dataUri ?? null;
  const lockup = dataUri(dark ? 'lockup-dark' : 'lockup-light');
  const mark = (dark ? dataUri('mark-dark') : null) ?? dataUri('mark');
  const background = valueIn(
    system.roles.find((role) => role.role === 'background'),
    dark,
  );
  const foreground = valueIn(
    system.roles.find((role) => role.role === 'foreground'),
    dark,
  );
  const colours = paletteRoles
    .map((name) =>
      valueIn(
        system.roles.find((role) => role.role === name),
        dark,
      ),
    )
    .filter((value): value is string => value !== null);
  return (
    <section
      data-testid={designTestIds.look}
      className="grid grid-cols-[250px_minmax(0,1fr)] overflow-hidden rounded-md border border-edge bg-panel touch:grid-cols-1"
    >
      <div
        data-testid={designTestIds.logo}
        className="grid place-items-center border-r border-edge p-[18px] touch:border-r-0 touch:border-b touch:p-3.5"
        style={background === null ? undefined : { backgroundColor: background }}
      >
        {lockup !== null ? (
          <img
            src={lockup}
            alt={system.name}
            className="w-[190px] max-w-full touch:max-h-14 touch:w-auto"
          />
        ) : (
          <span className="flex items-center gap-2.5">
            {mark === null ? null : <img src={mark} alt="" className="size-10 rounded-md" />}
            <b
              className="text-xl font-semibold"
              style={foreground === null ? undefined : { color: foreground }}
            >
              {system.name}
            </b>
          </span>
        )}
      </div>
      <div className="grid content-center gap-2.5 px-4 py-3.5 touch:p-4">
        <p className="m-0 max-w-[620px]">{system.look}</p>
        {colours.length === 0 ? null : (
          <div
            data-testid={designTestIds.palette}
            aria-hidden="true"
            className="flex h-6 max-w-[620px] overflow-hidden rounded-[5px] border border-edge touch:h-[22px]"
          >
            {colours.map((colour, index) => (
              <i
                key={index}
                className="block"
                style={{ backgroundColor: colour, flex: index < 2 ? 2 : 1 }}
              />
            ))}
          </div>
        )}
      </div>
    </section>
  );
}
