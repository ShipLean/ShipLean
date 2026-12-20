import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useReplyToRun } from '../ritualQueries';
import { ritualsTestIds as ids } from '../testIds';

/** What an admin has typed for the run and where the answer stands. It lives above the box, so it outlasts the box. */
export function useRunReply(projectId: string, ritualId: string, runId: string, waiting: boolean) {
  const [text, setText] = useState('');
  const reply = useReplyToRun(projectId, ritualId, runId);
  // A second click lands before React shows isPending.
  const sending = useRef(false);
  // The run moved on after it took the answer: the next question gets a box that is on again.
  const { reset, isSuccess } = reply;
  useEffect(() => {
    if (!waiting && isSuccess) reset();
  }, [waiting, isSuccess, reset]);
  const send = () => {
    const answer = text.trim();
    if (answer === '' || reply.isPending || reply.isSuccess || sending.current) return;
    sending.current = true;
    reply.mutate(answer, {
      onSuccess: () => setText(''),
      onSettled: () => {
        sending.current = false;
      },
    });
  };
  return { text, setText, reply, send };
}

export type RunReplyState = ReturnType<typeof useRunReply>;

// The reply box of a run that waits for an answer, with Send and the Stop control beside it. Send is off while the box is
// empty, while the answer is on its way and once it was taken while the run still shows Needs input: the same answer can't
// go out twice. A refusal leaves the text in the box.
export function RunReply({
  replying,
  stopping,
  stopControl,
}: {
  replying: RunReplyState;
  stopping: boolean;
  stopControl: ReactNode;
}) {
  const { text, setText, reply, send } = replying;
  const off = reply.isPending || reply.isSuccess || stopping;
  return (
    <div className="flex min-w-0 items-start gap-2">
      <textarea
        data-testid={ids.runReplyText}
        aria-label="Your reply"
        placeholder="Reply to the agent"
        rows={1}
        className="field min-w-0 flex-1 resize-y py-[5px] touch:min-h-(--touch-target)"
        value={text}
        disabled={off}
        onChange={(event) => setText(event.target.value)}
      />
      <button
        type="button"
        data-testid={ids.runReplySend}
        className="btn-signal"
        disabled={off || text.trim() === ''}
        onClick={send}
      >
        Send
      </button>
      {stopControl}
    </div>
  );
}

// The server's words when it refused the answer (someone answered first, the run is no longer waiting). The run is read again,
// so the box may be gone by now: the text stays, shown here so it isn't lost.
export function RunReplyRefusal({
  replying,
  waiting,
}: {
  replying: RunReplyState;
  waiting: boolean;
}) {
  const { reply, text } = replying;
  if (!reply.isError) return null;
  return (
    <div data-testid={ids.runActionError} role="alert" className="grid min-w-0 gap-1 text-alert">
      <p className="m-0">{reply.error.message}</p>
      {!waiting && text.trim() !== '' ? (
        <p className="m-0 whitespace-pre-wrap text-ink-muted">Your reply: {text}</p>
      ) : null}
    </div>
  );
}
