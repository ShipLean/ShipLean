import { lazy, Suspense } from 'react';
import { SourceBlock } from '../detail/source/SourceBlock';
import { extensionOf } from './language';

// The highlighter is loaded when a file opens, so no page carries it for prompts with no files.
const ColouredSource = lazy(() => import('./ColouredSource'));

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
  if (extension === 'md' || extension === 'markdown')
    return (
      // The limit is on the Markdown's own box, which takes the keyboard focus, so the arrow keys scroll it.
      <div
        data-testid={testId}
        className="min-w-0 [&>pre]:max-h-[70dvh] [&>pre]:overflow-auto [&>pre]:p-3"
      >
        <SourceBlock text={text} label={label} testId={`${testId}-markdown`} bleed />
      </div>
    );
  const plain = (
    <pre
      data-testid={`${testId}-loading`}
      className="m-0 px-3 py-2 font-mono text-[length:var(--text-sm)] leading-[1.55] whitespace-pre-wrap text-ink [overflow-wrap:anywhere]"
    >
      {text}
      {/* The coloured view shows the line after a last line end, and a pre alone doesn't. */}
      {text.endsWith('\n') ? '\n' : null}
    </pre>
  );
  return (
    <div
      data-testid={testId}
      role="group"
      aria-label={label}
      tabIndex={0}
      className="max-h-[70dvh] min-w-0 overflow-auto py-1"
    >
      <Suspense fallback={plain}>
        <ColouredSource name={name} text={text} plain={plain} />
      </Suspense>
    </div>
  );
}
