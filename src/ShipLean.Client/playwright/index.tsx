import { beforeMount } from '@playwright/experimental-ct-react/hooks';
import { configurePlatform } from '@shiplean/core/platform';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import '@fontsource-variable/inter';
import '../src/index.css';
import { setTheme, type Theme } from '../src/theme';
import { webPlatform } from '../src/webPlatform';
import './boardWidth.css';

// The web platform, as main.tsx configures it.
configurePlatform(webPlatform);

type HooksConfig = {
  route?: string;
  // The app's own theme, set before the first render. Left out, the page follows the browser's colour scheme.
  theme?: Theme;
  // For what fills the window in the app: AppRoutes, or a page with no side menu. Everything else is as wide as a board.
  fullWindow?: boolean;
};

beforeMount<HooksConfig>(async ({ App, hooksConfig }) => {
  if (hooksConfig?.theme) setTheme(hooksConfig.theme);
  // On #root, not a wrapper: mount() returns #root's only child, which has to stay the component the spec mounted.
  document.getElementById('root')!.classList.toggle('board-width', !hooksConfig?.fullWindow);
  // A fresh query cache per mount, no retries: a test stubs the API with page.route and sees its answer at once.
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  // The same shape as main.tsx: a data router with one splat route holding the mounted component.
  const router = createMemoryRouter([{ path: '*', element: <App /> }], {
    initialEntries: [hooksConfig?.route ?? '/'],
  });
  return (
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  );
});
