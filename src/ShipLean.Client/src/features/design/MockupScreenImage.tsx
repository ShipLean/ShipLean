import type { MockupScreenDto } from '@shiplean/core/api/design';

// A screen's picture for the theme the page is in: the dark partner in the dark theme when there is one, the light
// picture otherwise. The switch is CSS (the `dark` variant in index.css), so a theme change needs no render.
export function MockupScreenImage({
  screen,
  className = '',
  testId,
}: {
  screen: MockupScreenDto;
  className?: string;
  testId?: string;
}) {
  const { light, dark } = screen;
  return (
    <>
      <img
        data-testid={testId}
        data-theme-picture="light"
        src={light.url}
        alt={screen.name}
        className={dark ? `${className} dark:hidden` : className}
      />
      {dark ? (
        <img
          data-testid={testId}
          data-theme-picture="dark"
          src={dark.url}
          alt={screen.name}
          className={`${className} hidden dark:block`}
        />
      ) : null}
    </>
  );
}
