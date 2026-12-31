// The only modules that import the highlighter are this one and ColouredEditor, and both are loaded lazily: with
// ordinary imports the bundler drops what they don't use, and none of it is in a page's first load.
import { getFiletypeFromFileName } from '@pierre/diffs';
import { File } from '@pierre/diffs/react';
import { useCallback, useState, type ReactNode } from 'react';
import { currentThemeType, diffThemes, diffUnsafeCss } from '../../taskChanges/diffTheme';
import { extensionOf } from './language';

// The mock-up's code box: the prompt text's size and line height, 12px in from the edges. Of the 12px above and
// below, 4px is the scrolling box's own: without padding on it, the package opens a long file at its end.
const codeCss = `${diffUnsafeCss}
:host { --diffs-font-size: var(--text-sm); --diffs-line-height: 1.55; --diffs-gap-block: 8px; }
`;

/** How both the reader and the editor draw a file. */
export const codeOptions = {
  theme: diffThemes,
  disableFileHeader: true,
  disableLineNumbers: true,
  overflow: 'wrap',
  unsafeCSS: codeCss,
} as const;

/** `plain` stands in until the package has drawn the lines: it mounts an empty box first, and draws once its
 * highlighter has loaded. */
export default function ColouredSource({
  name,
  text,
  plain,
}: {
  name: string;
  text: string;
  plain: ReactNode;
}) {
  // The highlighter matches extensions by case.
  const lang = getFiletypeFromFileName(`file.${extensionOf(name)}`);
  const [drawn, setDrawn] = useState(false);
  const onPostRender = useCallback((node: HTMLElement) => {
    if (node.shadowRoot?.querySelector('[data-line]')) setDrawn(true);
  }, []);
  return (
    <>
      {drawn ? null : plain}
      {/* No height, not hidden: it draws at its real width. */}
      <div className={drawn ? undefined : 'h-0 overflow-hidden'}>
        <File
          file={{ name, contents: text, lang }}
          options={{ ...codeOptions, themeType: currentThemeType(), onPostRender }}
          className="block min-w-0 px-[5px]"
        />
      </div>
    </>
  );
}
