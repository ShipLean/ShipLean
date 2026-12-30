import { lazy, Suspense, useEffect, useRef, useState, type KeyboardEvent } from 'react';
import { currentThemeType, diffThemes, diffUnsafeCss } from '../../taskChanges/diffTheme';
import { extensionOf } from './language';

type EditorProps = {
  name: string;
  text: string;
  onChange: (text: string) => void;
  label: string;
  invalid?: boolean;
  testId?: string;
};

const lineFeeds = (text: string) => text.replace(/\r\n?/g, '\n');

// The editor and highlighter are loaded when a file opens, so the prompts page doesn't carry them.
const ColouredEditor = lazy(async () => {
  const [{ EditProvider, File, Virtualizer }, { Editor }, { getFiletypeFromFileName }] =
    await Promise.all([
      import('@pierre/diffs/react'),
      import('@pierre/diffs/edit'),
      import('@pierre/diffs'),
    ]);
  return {
    default: function Coloured({
      name,
      text,
      onChange,
      label,
      invalid,
      testId,
    }: Required<EditorProps>) {
      const lang = getFiletypeFromFileName(`file.${extensionOf(name)}`);
      // The editor owns the document once it opens, so what it was given stays as it was. It starts again only for a
      // text it did not report itself, or another language or label.
      const [session, setSession] = useState({ id: 0, seed: text, seen: text, text, lang, label });
      if (session.text !== text || session.lang !== lang || session.label !== label) {
        const restart = session.lang !== lang || session.label !== label || session.seen !== text;
        setSession({
          id: restart ? session.id + 1 : session.id,
          seed: restart ? text : session.seed,
          seen: text,
          text,
          lang,
          label,
        });
      }

      const textbox = useRef<HTMLElement | null>(null);
      const mark = () => {
        textbox.current?.setAttribute('data-testid', `${testId}-text`);
        textbox.current?.setAttribute('aria-invalid', String(invalid));
      };
      useEffect(mark);

      return (
        <EditProvider createEditor={(type, options, key) => new Editor(type, options, key)}>
          <Virtualizer className="max-h-[70dvh] min-h-24 overflow-auto py-1">
            <File
              key={session.id}
              // The editor names its text box after the file, so the file takes the label and the language is given.
              file={{ name: label, contents: lineFeeds(session.seed), lang }}
              edit
              editorOptions={{
                onAttach: (_, instance) => {
                  // The text box lives in the package's shadow root, where only the element itself can reach it.
                  const host = (instance as unknown as { fileContainer?: HTMLElement })
                    .fileContainer;
                  textbox.current =
                    host?.shadowRoot?.querySelector<HTMLElement>('[role="textbox"]') ?? null;
                  mark();
                },
              }}
              onEditChange={(event) => {
                const next = lineFeeds(event.editor.getText());
                setSession((current) => ({ ...current, seen: next }));
                onChange(next);
              }}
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
          </Virtualizer>
        </EditProvider>
      );
    },
  };
});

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
    if (event.key !== 'Shift') setLeaving(event.key === 'Escape');
  };

  return (
    <div
      data-testid={testId}
      onKeyDownCapture={onKeyDownCapture}
      data-invalid={invalid}
      // The ring is its own layer: the editor paints over an outline or an inset shadow on the box itself.
      className="relative min-w-0 [tab-size:2] after:pointer-events-none after:absolute after:inset-0 after:z-10 after:border-2 after:border-transparent after:content-[''] focus-within:after:border-signal data-[invalid=true]:after:border-alert"
    >
      <Suspense
        fallback={
          <pre className="m-0 px-3 font-mono text-[length:var(--text-xs)] whitespace-pre-wrap text-ink">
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
