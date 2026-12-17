/** Whether the page is in the dark theme now: an explicit data-theme wins over the OS preference (as tokens.css). */
export function isDarkTheme(): boolean {
  const explicit = document.documentElement.dataset.theme;
  if (explicit === 'light' || explicit === 'dark') return explicit === 'dark';
  return window.matchMedia('(prefers-color-scheme: dark)').matches;
}
