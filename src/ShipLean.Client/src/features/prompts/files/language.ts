// The label a file's row shows. Kept free of the highlighter, so a list of files loads none of it.
const labels: Readonly<Record<string, string>> = {
  bash: 'Shell',
  cs: 'C#',
  css: 'CSS',
  go: 'Go',
  htm: 'HTML',
  html: 'HTML',
  java: 'Java',
  js: 'JavaScript',
  json: 'JSON',
  jsx: 'JSX',
  markdown: 'Markdown',
  md: 'Markdown',
  ps1: 'PowerShell',
  py: 'Python',
  rb: 'Ruby',
  rs: 'Rust',
  sh: 'Shell',
  sql: 'SQL',
  toml: 'TOML',
  ts: 'TypeScript',
  tsx: 'TSX',
  xml: 'XML',
  yaml: 'YAML',
  yml: 'YAML',
};

/** The extension in lower case, or '' when the name has none. */
export function extensionOf(name: string): string {
  const dot = name.lastIndexOf('.');
  return dot < 0 ? '' : name.slice(dot + 1).toLowerCase();
}

export function languageLabel(name: string): string {
  return labels[extensionOf(name)] ?? 'Text';
}
