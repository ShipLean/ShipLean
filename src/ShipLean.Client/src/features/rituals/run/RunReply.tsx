import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useReplyToRun } from '../ritualQueries';
import { ritualsTestIds as ids } from '../testIds';

/**
 * What an admin has typed for the open question and where the answer stands. It lives above the box, so it outlasts the box.
 * Both the text and the lock after Send belong to the question (the id of its elicitation), not to the run: a new question
 * starts with an empty box that is on, also when its text equals the old one.
 */
export function useRunReply(
  projectId: string,
  ritualId: string,
  runId: string,
  questionKey: string,
) {
  const [draft, setDraft] = useState({ key: questionKey, text: '' });
  const [sentFor, setSentFor] = useState<string | null>(null);
  const reply = useReplyToRun(projectId, ritualId, runId);
  const text = draft.key === questionKey ? draft.text : '';
  const setText = (value: string) => setDraft({ key: questionKey, text: value });
  // A second click lands before React shows isPending. The guard belongs to a question: when the next one arrives while an
  // answer is on its way, reset() drops that answer's callbacks, so nothing would ever clear a flag that is the same for all.
  const sending = useRef<string | null>(null);
  // A refusal belongs to the question it was for.
  const { reset } = reply;
  useEffect(() => {
    reset();
  }, [questionKey, reset]);
  // Between the server taking the answer and the next read showing it (a prompt after the question), the box stays off.
  const taken = sentFor === questionKey;
  const send = () => {
    const answer = text.trim();
    if (answer === '' || reply.isPending || taken || sending.current === questionKey) return;
    const key = questionKey;
    sending.current = key;
    reply.mutate(answer, {
      onSuccess: () => {
        setSentFor(key);
        // Only what was typed for this question: the text for a later one stays.
        setDraft((current) => (current.key === key ? { key, text: '' } : current));
      },
      onSettled: () => {
        if (sending.current === key) sending.current = null;
      },
    });
  };
  return { text, setText, reply, send, taken };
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
  const { text, setText, reply, send, taken } = replying;
  const off = reply.isPending || taken || stopping;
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
        className="btn-signal touch:min-h-(--touch-target)"
        disabled={off || text.trim() === ''}
        onClick={send}
      >
        Send
      </button>
      {stopControl}
    </div>
  );
}

// What stays on screen when the box is gone but the person had typed: the server's words when it refused the answer (someone
// answered first), and the text itself, which is never lost. Also when someone else's answer took the box away.
export function RunReplyRefusal({
  replying,
  waiting,
}: {
  replying: RunReplyState;
  waiting: boolean;
}) {
  const { reply, text } = replying;
  const unsent = !waiting && text.trim() !== '';
  if (!reply.isError && !unsent) return null;
  const body = (
    <>
      {reply.isError ? <p className="m-0">{reply.error.message}</p> : null}
      {unsent ? <p className="m-0 whitespace-pre-wrap text-ink-muted">Your reply: {text}</p> : null}
    </>
  );
  return reply.isError ? (
    <div data-testid={ids.runActionError} role="alert" className="grid min-w-0 gap-1 text-alert">
      {body}
    </div>
  ) : (
    <div className="grid min-w-0 gap-1">{body}</div>
  );
}
