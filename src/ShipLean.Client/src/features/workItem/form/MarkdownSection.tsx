import { lazy, Suspense, useMemo, useState, type MouseEvent } from 'react';
import { fullscreen } from '@uiw/react-md-editor/commands';
import { useLocation } from 'react-router-dom';
import { postDescriptionTicketOpened } from '@shiplean/core/api/usageApi';
import { Markdown } from '../../../components/Markdown';
import { useTouchShell } from '../../../touch/useTouchShell';
import { matchRoute } from '../../../routes';
import { useItemMarkdown } from '../../feature/featureApi';
import { opensInModal } from '../../itemPeek/opensInModal';
import { useItemPeek } from '../../itemPeek/useItemPeek';
import { ExternalImageNote } from './description/ExternalImageNote';
import { PasteStatus } from './description/PasteStatus';
import { useExternalImages } from './description/useExternalImages';
import { usePasteImage } from './description/usePasteImage';
import { linkDescriptionTickets } from './linkDescriptionTickets';
import './markdownEditor.css';

// The editor pulls in a markdown parser it only uses for its own preview, which this screen does not show.
// Load it when Edit is opened so the rest of the app does not carry that code.
const MDEditor = lazy(() => import('@uiw/react-md-editor/nohighlight'));

export interface MarkdownSectionIds {
  section: string;
  view: string;
  edit: string;
  input: string;
  preview: string;
  pasting: string;
  pasteError: string;
  externalNote: string;
}

// A markdown field with View and Edit. Edit is the toolbar editor (bold, lists, links, code), 320px tall, writing the
// same markdown string as before. View shows the server's HTML: the item's own while the text is unchanged, otherwise a
// render of the draft through POST /api/markdown/render, with images resolved against `workItemId`'s attachments
// when it is given. For a story or task description, `ticketLinks` then turns a same-project key in that HTML into a
// link: a plain click opens it in the item overlay, and the href stays the full page. The editor's own preview stays
// off: that preview renders markdown in the browser, including raw HTML, and does not know about attachments. With a
// work item id, pasting an image attaches it (and refreshes `attachmentsKey`), and Save asks before the draft's
// external images go in.
export function MarkdownSection({
  title,
  field,
  emptyText,
  value,
  savedValue,
  savedHtml,
  changed,
  ids,
  workItemId,
  attachmentsKey,
  ticketLinks,
  onChange,
}: {
  title: string;
  field: string;
  emptyText: string;
  value: string;
  savedValue: string;
  savedHtml: string;
  changed: boolean;
  ids: MarkdownSectionIds;
  workItemId?: string;
  attachmentsKey?: readonly unknown[];
  ticketLinks?: { projectKey: string; itemKey: string; projectId: string };
  onChange: (markdown: string) => void;
}) {
  const [editing, setEditing] = useState(false);
  const { touch } = useTouchShell();
  const { pathname, search } = useLocation();
  const { open } = useItemPeek();
  const unchanged = value === savedValue;
  const rendered = useItemMarkdown(
    value,
    workItemId,
    !editing && !unchanged && value.trim() !== '',
  );
  const externalImages = useExternalImages(value, !unchanged, workItemId, title);
  const paste = usePasteImage({ workItemId, attachmentsKey, value, onChange });
  const html = unchanged ? savedHtml : (rendered.data?.html ?? '');
  const shownHtml = useMemo(
    () =>
      ticketLinks
        ? linkDescriptionTickets(html, ticketLinks.projectKey, ticketLinks.itemKey)
        : html,
    [html, ticketLinks],
  );
  const onTicketClick = (event: MouseEvent<HTMLDivElement>) => {
    if (!ticketLinks || event.defaultPrevented || !(event.target instanceof Element)) return;
    const anchor = event.target.closest('a[data-item-key]');
    if (!(anchor instanceof HTMLAnchorElement) || !event.currentTarget.contains(anchor)) return;
    const targetKey = anchor.getAttribute('data-item-key');
    if (!targetKey) return;
    // Count the click even when unsaved changes then keep this item open: the click happened.
    void postDescriptionTicketOpened(ticketLinks.projectId).catch(() => undefined);
    const here = matchRoute(pathname, search);
    const openKey = here !== undefined && 'key' in here.params ? here.params.key : undefined;
    const plainLeftClick =
      event.button === 0 && !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey;
    if (!plainLeftClick || !opensInModal(here, openKey, ticketLinks.projectKey)) return;
    event.preventDefault();
    open(targetKey);
  };
  // Desktop marks the chosen side in soft blue like the mock-up's `.seg`; touch keeps the solid accent.
  const toggle = (on: boolean) =>
    touch
      ? `px-2.5 text-[length:var(--text-sm)] ${on ? 'bg-signal font-semibold text-signal-ink' : 'bg-panel text-ink hover:bg-signal-soft'}`
      : `px-2 text-[length:var(--text-xs)] ${on ? 'bg-signal-soft font-semibold text-ink' : 'bg-panel text-ink-muted hover:bg-signal-soft hover:text-ink'}`;
  return (
    <section
      data-testid={ids.section}
      data-field={field}
      className="grid grid-cols-[minmax(0,1fr)] gap-2"
    >
      <header className="flex items-center gap-2">
        <h2 className="flex items-center gap-1 text-[length:var(--text-md)] font-semibold">
          {title}
          {changed ? (
            <span
              role="img"
              aria-label="Unsaved change"
              className="size-1.5 rounded-full bg-signal"
            />
          ) : null}
        </h2>
        <div
          role="group"
          aria-label={`${title} mode`}
          className="ml-auto inline-flex h-6 touch:h-[calc(var(--touch-target)+2px)] overflow-hidden rounded-control border border-edge"
        >
          <button
            type="button"
            data-testid={ids.view}
            aria-pressed={!editing}
            className={`${toggle(!editing)}${touch ? '' : ' border-r border-edge'}`}
            onClick={() => setEditing(false)}
          >
            View
          </button>
          <button
            type="button"
            data-testid={ids.edit}
            aria-pressed={editing}
            className={toggle(editing)}
            onClick={() => setEditing(true)}
          >
            Edit
          </button>
        </div>
      </header>
      {editing ? (
        <Suspense
          fallback={
            <div className="h-[320px] rounded-control border border-edge bg-panel" aria-hidden />
          }
        >
          <MDEditor
            className="work-item-markdown"
            value={value}
            preview="edit"
            height={320}
            overflow={false}
            extraCommands={[fullscreen]}
            textareaProps={{
              'aria-label': `${title} (markdown)`,
              onPaste: paste.onPaste,
              // The editor's prop type has no data-* attributes. The textarea renders this one, which the tests fill.
              ...({ 'data-testid': ids.input } as { 'data-testid': string }),
            }}
            onChange={(next) => onChange(next ?? '')}
          />
        </Suspense>
      ) : value.trim() === '' ? (
        <span className="text-[length:var(--text-sm)] text-ink-muted">{emptyText}</span>
      ) : (
        <div data-testid={ids.preview} onClick={ticketLinks ? onTicketClick : undefined}>
          <Markdown html={shownHtml} />
        </div>
      )}
      <PasteStatus
        pasting={paste.pasting}
        error={paste.error}
        ids={{ pasting: ids.pasting, error: ids.pasteError }}
      />
      <ExternalImageNote sources={externalImages} testId={ids.externalNote} />
    </section>
  );
}
