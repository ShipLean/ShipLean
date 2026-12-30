import { getFiletypeFromFileName } from '@pierre/diffs';
import { Editor, type EditorInitialState } from '@pierre/diffs/edit';
import { EditProvider, File, Virtualizer } from '@pierre/diffs/react';
import { useCallback, useEffect, useRef, useState, type KeyboardEvent } from 'react';
import { currentThemeType } from '../../taskChanges/diffTheme';
import { codeOptions } from './ColouredSource';
import { extensionOf } from './language';

type Props = {
  name: string;
  text: string;
  onChange: (text: string) => void;
  label: string;
  invalid: boolean;
  testId: string;
};

// The package names a file's language and its text box after the file. The language is given, and the box is named
// here, so the name stays the same and renaming the file doesn't start the editor again.
const fileName = 'file';

const start = { line: 0, character: 0 };

const lineFeeds = (text: string) => text.replace(/\r\n?/g, '\n');

export default function ColouredEditor({ name, text, onChange, label, invalid, testId }: Props) {
  const lang = getFiletypeFromFileName(`file.${extensionOf(name)}`);
  // The editor owns the document once it opens, so what it was given stays as it was. It starts again for a text it
  // did not report itself. Another language starts it again only while nothing is typed, because the package drops
  // the undo history with it: after that the new colours come with the next opening.
  const [session, setSession] = useState({
    id: 0,
    seed: text,
    seen: text,
    text,
    lang,
    typed: false,
  });
  const replaced = session.text !== text && session.seen !== text;
  const recolour = session.lang !== lang && !session.typed;
  if (replaced || recolour) {
    setSession({ id: session.id + 1, seed: text, seen: text, text, lang, typed: false });
  } else if (session.text !== text) {
    setSession({ ...session, text });
  }

  const editor = useRef<Editor<'file'> | null>(null);
  const host = useRef<HTMLElement | null>(null);
  // The text box lives in the package's shadow root, where only the element itself can reach it.
  const mark = () => {
    const box = host.current?.shadowRoot?.querySelector('[role="textbox"]');
    box?.setAttribute('data-testid', `${testId}-text`);
    box?.setAttribute('aria-label', label);
    box?.setAttribute('aria-description', 'Press Escape, then Tab, to leave the editor.');
    box?.setAttribute('aria-invalid', String(invalid));
  };
  const latestMark = useRef(mark);
  useEffect(() => {
    latestMark.current = mark;
    mark();
  });
  // The package writes its own name on the box each time it draws, so ours goes back on after each.
  const onPostRender = useCallback((node: HTMLElement) => {
    host.current = node;
    latestMark.current();
  }, []);

  // Escape closes the package's find panel and would leave the focus on the page.
  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'Escape' && event.nativeEvent.composedPath()[0] instanceof HTMLInputElement) {
      editor.current?.focus();
    }
  };

  return (
    <div onKeyDown={onKeyDown}>
      <EditProvider
        createEditor={(type, options, key) =>
          // Without a caret the box takes the focus and ignores what is typed, after Tab for one. The package gives
          // this one in the same step that makes the box editable; onAttach comes a frame later, which is too late.
          new Editor(
            type,
            {
              ...options,
              initialState: {
                type,
                editor: { selections: [{ start, end: start, direction: 0 }] },
              } as EditorInitialState<typeof type, undefined>,
            },
            key,
          )
        }
      >
        <Virtualizer className="max-h-[70dvh] min-h-24 overflow-auto py-1">
          <File
            key={session.id}
            file={{ name: fileName, contents: lineFeeds(session.seed), lang: session.lang }}
            edit
            editorOptions={{
              onAttach: (attached) => {
                editor.current = attached;
                latestMark.current();
              },
            }}
            onEditChange={(event) => {
              const next = lineFeeds(event.editor.getText());
              setSession((current) => ({ ...current, seen: next, typed: true }));
              onChange(next);
            }}
            options={{ ...codeOptions, themeType: currentThemeType(), onPostRender }}
            className="block min-w-0 px-[5px]"
          />
        </Virtualizer>
      </EditProvider>
    </div>
  );
}
