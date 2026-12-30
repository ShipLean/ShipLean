import { lazy, Suspense, useState, type KeyboardEvent } from 'react';

type EditorProps = {
  name: string;
  text: string;
  onChange: (text: string) => void;
  label: string;
  invalid?: boolean;
  testId?: string;
};

// The editor and highlighter are loaded when a file opens, so no page carries them for prompts with no files.
const ColouredEditor = lazy(() => import('./ColouredEditor'));

/** A prompt's file in an editor coloured by its extension. Lines end with a line feed. */
export function FileEditor({
  name,
  text,
  onChange,
  label,
  invalid = false,
  testId = 'prompts-file-editor',
}: EditorProps) {
  // Tab indents. Escape and then Tab moves on, so a keyboard can leave the box.
  const [leaving, setLeaving] = useState(false);
  const onKeyDownCapture = (event: KeyboardEvent) => {
    if (leaving && event.key === 'Tab') event.stopPropagation();
    // Escape in the find panel only closes the panel.
    const inPanel = event.nativeEvent.composedPath()[0] instanceof HTMLInputElement;
    if (event.key !== 'Shift') setLeaving(event.key === 'Escape' && !inPanel);
  };

  return (
    <div
      data-testid={testId}
      onKeyDownCapture={onKeyDownCapture}
      onBlur={() => setLeaving(false)}
      data-invalid={invalid}
      // The ring is its own layer: the editor paints over an outline or an inset shadow on the box itself.
      className="relative min-w-0 [tab-size:2] after:pointer-events-none after:absolute after:inset-0 after:z-10 after:border-2 after:border-transparent after:content-[''] focus-within:after:border-signal data-[invalid=true]:after:border-alert"
    >
      <Suspense
        fallback={
          <pre className="m-0 p-3 font-mono text-[length:var(--text-sm)] leading-[1.55] whitespace-pre-wrap text-ink">
            {text}
          </pre>
        }
      >
        <ColouredEditor
          name={name}
          text={text}
          onChange={onChange}
          label={label}
          invalid={invalid}
          testId={testId}
        />
      </Suspense>
    </div>
  );
}
