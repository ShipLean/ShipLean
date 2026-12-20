import type { ProjectDto } from '@shiplean/core/api/projects';
import type { AgentSessionDto } from '@shiplean/core/api/agentSessions';
import type { RitualRunDetailDto, RitualRunState } from '@shiplean/core/api/rituals';
import { SessionBody } from '../../agentPanel/SessionBody';
import { agentPanelTestIds as agent } from '../../agentPanel/testIds';
import { RunStateChip } from '../parts/RunStateChip';
import { ritualsTestIds as ids } from '../testIds';
import { RunActions } from './RunActions';
import { RunReplyRefusal, useRunReply } from './RunReply';

const note = 'text-[length:var(--text-xs)] text-ink-muted touch:text-[length:var(--text-sm)]';

// The line beside the chip (design/screens/ritual.light.png, ritual-run-question.light.png): a run that waits for an answer says
// since when; a run that works says when it last did something; one that ended says when, and as whom it ran.
function sessionLine(state: RitualRunState, session: AgentSessionDto, actsAsName: string) {
  if (state === 'needsInput') {
    return `Started ${session.startedLabel} · waiting since ${session.lastActivityLabel}`;
  }
  const since =
    session.endedLabel === null
      ? `last activity ${session.lastActivityLabel}`
      : `ended ${session.endedLabel}`;
  return `Started ${session.startedLabel} · ${since} · as ${actsAsName}`;
}

// The run itself: the connection, the state and when, the session's links and activities, the question or the closing
// message, and for an admin the reply box and Stop. The server already left out what a member may not see (the delivery
// attempts, the detail of an error), so this shows what it is given. Text from the agent is text, never markup.
export function RunBody({
  project,
  ritualId,
  runId,
  detail,
  canManage,
}: {
  project: ProjectDto;
  ritualId: string;
  runId: string;
  detail: RitualRunDetailDto;
  canManage: boolean;
}) {
  const { run, session, question, closingMessage, nextDueLabel, actsAsName } = detail;
  // The server takes an answer by adding a prompt activity (no signal) after the question and leaves the run in Needs input until
  // the agent acts. So the open question is the session's last elicitation, and it is answered when such a prompt follows it
  // (a stop prompt carries the signal `stop` and is not an answer). A waiting run whose log has no elicitation (the question
  // comes from the read alone) is shown as it always was: the question and a box.
  const log = session?.activities ?? [];
  const needsInput = run.state === 'needsInput';
  const lastIndex = log.reduce(
    (found, activity, index) => (activity.type === 'elicitation' ? index : found),
    -1,
  );
  const lastQuestion = lastIndex < 0 ? undefined : log[lastIndex];
  const open = needsInput ? lastQuestion : undefined;
  const answered =
    open !== undefined &&
    log.slice(lastIndex + 1).some((activity) => activity.type === 'prompt' && !activity.signal);
  const waiting = needsInput && question !== null && !answered;
  // The reply belongs to the session's last question, whatever state the run is in now, so a refusal and the text typed for
  // it outlast the run's move to Working.
  const replying = useRunReply(project.id, ritualId, runId, lastQuestion?.id ?? 'no-question');
  // The question box shows an open question, so the list leaves it out (by its id); an answered one stays in the list.
  const withoutQuestion =
    waiting && open !== undefined ? log.filter((activity) => activity.id !== open.id) : log;
  // The closing message has its own box, so the thought and response at the end of the log that say the same words are left out.
  let end = withoutQuestion.length;
  while (
    closingMessage !== null &&
    end > 0 &&
    (withoutQuestion[end - 1].type === 'response' || withoutQuestion[end - 1].type === 'thought') &&
    withoutQuestion[end - 1].body === closingMessage
  ) {
    end -= 1;
  }
  const activities = withoutQuestion.slice(0, end);

  // The question shown, nothing else to list: leave out the empty body so it doesn't add a gap.
  const bodyIsEmpty =
    waiting &&
    session !== null &&
    activities.length === 0 &&
    session.urls.length === 0 &&
    session.plan.length === 0 &&
    session.live;

  return (
    <section
      data-testid={ids.runPanel}
      data-run-id={runId}
      data-state={run.state}
      aria-label="Run"
      className="grid min-w-0 gap-[10px] rounded-[8px] border border-edge bg-panel px-[14px] py-3 text-[length:var(--text-sm)] [overflow-wrap:anywhere] touch:leading-[var(--leading)]"
    >
      <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
        {session === null ? null : (
          <b data-testid={agent.connection} className="font-semibold">
            {session.connectionName}
          </b>
        )}
        <RunStateChip state={run.state} />
        {session === null ? (
          <span data-testid={ids.runDue} className={note}>
            Due {run.dueLabel}
          </span>
        ) : (
          <span data-testid={ids.runSession} className={note}>
            {sessionLine(run.state, session, actsAsName)}
          </span>
        )}
      </div>
      {session === null ? (
        <p data-testid={ids.runText} className="m-0 min-w-0">
          {run.text}
        </p>
      ) : bodyIsEmpty ? null : (
        <SessionBody
          session={{ ...session, activities }}
          replyHint={false}
          showEnd={run.state !== 'completed'}
          showEmpty={!waiting && activities.length === log.length}
        />
      )}
      {waiting ? (
        <div
          data-testid={ids.runQuestion}
          className="min-w-0 rounded-control border-l-2 border-l-caution bg-sunken px-2.5 py-2 whitespace-pre-wrap"
        >
          <b className="font-semibold">The agent asks:</b> {question}
        </div>
      ) : null}
      {answered ? (
        <p data-testid={ids.runAnswered} className="m-0 text-ink-muted">
          Answer sent. The agent hasn&apos;t picked it up yet.
        </p>
      ) : null}
      {waiting || answered ? (
        <p className="m-0 text-ink-muted">
          {nextDueLabel === null
            ? 'New runs are skipped while this one waits.'
            : `New runs are skipped while this one waits. Next due: ${nextDueLabel}.`}
        </p>
      ) : null}
      {closingMessage === null ? null : (
        <section
          data-testid={ids.runClosing}
          aria-label="Closing message"
          className="grid min-w-0 gap-1 rounded-control border-l-2 border-l-edge bg-sunken px-2.5 py-2 touch:gap-[5px]"
        >
          <div className="text-[length:var(--text-2xs)] font-semibold tracking-wide text-ink-muted uppercase">
            Closing message
          </div>
          <div className="min-w-0 whitespace-pre-wrap">{closingMessage}</div>
        </section>
      )}
      {canManage && session?.live ? (
        <RunActions
          project={project}
          ritualId={ritualId}
          runId={runId}
          waiting={waiting}
          replying={replying}
          stopRequested={session.stopRequested}
        />
      ) : null}
      {canManage ? <RunReplyRefusal replying={replying} waiting={waiting} /> : null}
    </section>
  );
}
