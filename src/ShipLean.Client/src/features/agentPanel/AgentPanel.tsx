import { useEffect, useRef, useSyncExternalStore } from 'react';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { SessionBody } from './SessionBody';
import { SessionHeader, SessionResult } from './SessionHeader';
import { useAgentPanel } from './agentPanelApi';
import { clearReveal, pendingReveal, subscribeReveal } from './revealAgentPanel';
import { StartWarning } from './StartWarning';
import { agentPanelTestIds as ids } from './testIds';

const button =
  'h-[var(--control-height)] rounded-control border border-edge px-3 text-[length:var(--text-sm)] hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal disabled:opacity-60';

// The agent on this item: the current session (header, links, plan, activity log), Stop while it is live, Start agent when
// none is, and earlier sessions folded away. Everything comes from one view model; it stays out of the way (renders nothing)
// for an item with no session in a project with no agent connection, and while loading or if the load fails.
export function AgentPanel({ project, itemKey }: { project: ProjectDto; itemKey: string }) {
  const { query, start, stop, lock } = useAgentPanel(project.id, itemKey);
  const heading = useRef<HTMLHeadingElement>(null);
  const panel = query.data;
  const section = useRef<HTMLElement>(null);
  const wanted = useSyncExternalStore(subscribeReveal, pendingReveal) === itemKey;
  const drawn = panel?.visible === true;
  // A screen asked for this item's panel: it comes into view once it is drawn.
  useEffect(() => {
    if (!wanted || !drawn || !section.current) return;
    section.current.scrollIntoView({ block: 'start' });
    clearReveal();
  }, [wanted, drawn]);
  if (!panel?.visible) return null;
  const [current, ...earlier] = panel.sessions;
  const failure = start.error ?? stop.error;
  // A move that could not start an agent says why in the notice, with the same sentence.
  const blocked =
    !panel.availability.canStart &&
    panel.availability.reason !== 'liveSession' &&
    !panel.automationNotice?.includes(panel.availability.message);
  const moveOf = (id: string) => (lock?.sessionId === id ? lock.moveLabel : undefined);
  return (
    <section
      ref={section}
      data-testid={ids.panel}
      aria-label="Agent"
      className="grid max-w-[780px] gap-3 rounded-control border border-edge bg-panel p-3"
    >
      <header className="flex items-center gap-2">
        <h2 ref={heading} tabIndex={-1} className="text-[length:var(--text-md)] font-semibold">
          Agent
        </h2>
        <span className="flex-1" />
        {current?.live ? (
          current.stopRequested ? (
            <span
              data-testid={ids.stopping}
              className="text-[length:var(--text-xs)] text-ink-muted"
            >
              Stopping…
            </span>
          ) : (
            <button
              type="button"
              data-testid={ids.stop}
              className={button}
              disabled={stop.isPending}
              title={current.stateLocked ? 'Stops the agent and unlocks the state.' : undefined}
              onClick={() => {
                // The button is turned off and then replaced: a keyboard's focus would drop to the page.
                heading.current?.focus();
                stop.mutate();
              }}
            >
              Stop
            </button>
          )
        ) : null}
        {panel.availability.canStart ? (
          <button
            type="button"
            data-testid={ids.start}
            className={button}
            disabled={start.isPending}
            onClick={() => start.mutate()}
          >
            Start agent
          </button>
        ) : null}
        <StartWarning availability={panel.availability} />
      </header>
      {failure ? (
        <p
          data-testid={ids.actionError}
          role="alert"
          className="m-0 text-[length:var(--text-sm)] text-alert"
        >
          {failure.message}
        </p>
      ) : null}
      {blocked ? (
        <p
          data-testid={ids.startBlocked}
          className="m-0 text-[length:var(--text-sm)] text-ink-muted"
        >
          {panel.availability.message}
        </p>
      ) : null}
      {panel.automationNotice ? (
        <p
          data-testid={ids.notice}
          className="m-0 text-[length:var(--text-sm)] wrap-anywhere text-ink-muted"
        >
          {panel.automationNotice}
        </p>
      ) : null}
      {current ? (
        <div data-testid={ids.current} className="grid gap-3">
          <SessionHeader session={current} move={moveOf(current.id)} />
          <SessionResult session={current} />
          <SessionBody
            session={current}
            retry={
              panel.availability.canStart
                ? { pending: start.isPending, onRetry: () => start.mutate() }
                : undefined
            }
          />
        </div>
      ) : null}
      {earlier.length > 0 ? (
        <div data-testid={ids.earlier} className="grid gap-1 border-t border-edge/60 pt-2">
          <h3 className="m-0 text-[length:var(--text-xs)] font-semibold text-ink-muted">
            Earlier sessions
          </h3>
          {earlier.map((session) => (
            <details key={session.id} data-testid={ids.earlierSession} className="grid gap-2">
              <summary className="cursor-pointer">
                <span className="inline-flex max-w-[calc(100%-1.5em)] align-top">
                  <SessionHeader session={session} move={moveOf(session.id)} />
                </span>
                <SessionResult session={session} className="mt-2.5" />
              </summary>
              <div className="pt-2">
                <SessionBody session={session} />
              </div>
            </details>
          ))}
        </div>
      ) : null}
    </section>
  );
}
