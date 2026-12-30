import { lazy, Suspense } from 'react';
import { currentThemeType, diffThemes, diffUnsafeCss } from '../../taskChanges/diffTheme';
import { SourceBlock } from '../detail/source/SourceBlock';
import { extensionOf } from './language';

// The highlighter is loaded when a file opens, so the prompts page doesn't carry it for prompts with no files.
const ColouredSource = lazy(async () => {
  const [{ File }, { getFiletypeFromFileName }] = await Promise.all([
    import('@pierre/diffs/react'),
    import('@pierre/diffs'),
  ]);
  return {
    default: function Coloured({ name, text }: { name: string; text: string }) {
      // The highlighter matches extensions by case.
      const lang = getFiletypeFromFileName(`file.${extensionOf(name)}`);
      return (
        <File
          file={{ name, contents: text, lang }}
          options={{
            theme: diffThemes,
            themeType: currentThemeType(),
            disableFileHeader: true,
            disableLineNumbers: true,
            overflow: 'wrap',
            unsafeCSS: diffUnsafeCss,
          }}
          className="block min-w-0"
        />
      );
    },
  };
});

/** A prompt's file, read only, coloured by its extension. Markdown looks as it does in the prompt. */
export function FileSource({
  name,
  text,
  label,
  testId = 'prompts-file-source',
}: {
  name: string;
  text: string;
  label: string;
  testId?: string;
}) {
  const extension = extensionOf(name);
  if (extension === 'md')
    return (
      <div data-testid={testId} className="min-w-0 p-3">
        <SourceBlock text={text} label={label} bleed />
      </div>
    );
  return (
    <div
      data-testid={testId}
      role="group"
      aria-label={label}
      tabIndex={0}
      className="max-h-[70dvh] min-w-0 overflow-auto py-1"
    >
      <Suspense
        fallback={
          <pre
            data-testid={`${testId}-loading`}
            className="m-0 px-3 font-mono text-[length:var(--text-xs)] whitespace-pre-wrap text-ink"
          >
            {text}
          </pre>
        }
      >
        <ColouredSource name={name} text={text} />
      </Suspense>
    </div>
  );
}
