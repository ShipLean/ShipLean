import { getFiletypeFromFileName } from '@pierre/diffs';

// Languages the highlighter knows that are not source. A spreadsheet, a log and a document keep the download.
// HTML and Markdown already open on their own pages.
const notSource = new Set(['text', 'csv', 'log', 'asciidoc', 'html', 'markdown']);

function languageOf(name: string): string | null {
  const language = getFiletypeFromFileName(name);
  return notSource.has(language) ? null : language;
}

/** The highlighter language for a source file, or null when the name is not one. The extension match ignores case. */
export function codeLanguage(name: string): string | null {
  const direct = languageOf(name);
  if (direct !== null) return direct;
  const lowered = name.replace(/\.([^.]+)$/, (_, ext: string) => `.${ext.toLowerCase()}`);
  return lowered === name ? null : languageOf(lowered);
}

export function isCodeFile(name: string): boolean {
  return codeLanguage(name) !== null;
}

/** Past this the dialog says the file is too big and offers the download, instead of colouring it. */
export const codePreviewLimitBytes = 512 * 1024;
