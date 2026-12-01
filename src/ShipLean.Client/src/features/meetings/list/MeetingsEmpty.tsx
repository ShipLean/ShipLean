import { meetingsListTestIds as ids } from '../listTestIds';

const PROMPT =
  'Add yesterday\'s Plaud recording "Checkout design review" to SHIP as a meeting with add_meeting: title, start time, transcript, summary and the speaker names.';

// The ShipLean docs page for meetings (docs.shiplean.app/ui/meetings); the same host the agent setup guides link to.
export const MEETINGS_DOCS_URL = 'https://docs.shiplean.app/ui/meetings/';

const box =
  'mx-auto my-14 grid max-w-[560px] justify-items-start gap-3 rounded-lg border border-edge bg-panel p-5';

// Nothing to show: no meetings yet (there is no Add button; meetings come in over MCP, so the page offers a prompt to give
// an agent), or the filters match none.
export function MeetingsEmpty({ filtered, onClear }: { filtered: boolean; onClear: () => void }) {
  if (filtered) {
    return (
      <div data-testid={ids.noMatch} className={`${box} touch:mx-4`}>
        <h2 className="text-lg font-semibold">No meetings match</h2>
        <p className="text-sm text-ink-muted">
          Search looks at titles and summaries only, not transcripts. Searching inside transcripts
          comes with SHIP-2340.
        </p>
        <button type="button" className="btn" data-testid={ids.clear} onClick={onClear}>
          Clear filters
        </button>
      </div>
    );
  }
  return (
    <div data-testid={ids.empty} className={`${box} touch:mx-4`}>
      <h2 className="text-lg font-semibold">No meetings yet</h2>
      <p className="text-sm text-ink-muted">
        Meetings are added by an agent over MCP, usually straight after the call, with the
        transcript and summary from your transcription tool (Plaud, Teams, Otter, Zoom). They arrive
        with no links; you link them to work afterwards.
      </p>
      <pre className="w-full rounded-md border border-edge bg-canvas p-3 font-mono text-xs leading-relaxed whitespace-pre-wrap">
        {PROMPT}
      </pre>
      <div className="flex flex-wrap gap-2">
        <button
          type="button"
          className="btn"
          data-testid={ids.copyPrompt}
          onClick={() => void navigator.clipboard.writeText(PROMPT)}
        >
          Copy prompt
        </button>
        <a
          className="btn-plain"
          data-testid={ids.docsLink}
          href={MEETINGS_DOCS_URL}
          target="_blank"
          rel="noreferrer"
        >
          How meetings work
        </a>
      </div>
    </div>
  );
}
