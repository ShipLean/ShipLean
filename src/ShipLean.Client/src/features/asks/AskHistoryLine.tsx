import type { AskHistoryLineDto } from '@shiplean/core/api/asks';
import { Avatar } from '../../components/Avatar';
import { useTouchShell } from '../../touch/useTouchShell';
import { railEntryClass } from '../workItem/side/railEntry';
import type { AskHistoryLineProps } from './regions';
import { asksTestIds as ids } from './testIds';

// The design cuts a long answer to 58 characters plus an ellipsis once it passes 60.
const cut = (text: string) => (text.length > 60 ? `${text.slice(0, 58)}…` : text);

function wording(line: AskHistoryLineDto): {
  verb: string;
  before?: string;
  detail: string | null;
} {
  const to = line.to ? cut(line.to) : null;
  switch (line.kind) {
    case 'raised':
      return { verb: `raised ${line.badge}`, detail: null };
    case 'asked':
      return { verb: `asked ${line.badge}`, detail: null };
    case 'answered':
      return { verb: `answered ${line.badge}`, detail: to };
    case 'confirmed':
      return { verb: `confirmed ${line.badge}`, detail: to };
    case 'changed':
      return {
        verb: `changed ${line.badge}`,
        before: line.from && to ? `${cut(line.from)} → ` : undefined,
        detail: to,
      };
    case 'edited':
      return { verb: `edited ${line.badge}`, detail: null };
    case 'withdrawn':
      return { verb: `withdrew ${line.badge}`, detail: null };
  }
}

const badgeTone: Partial<Record<AskHistoryLineDto['kind'], string>> = {
  confirmed: 'border-good/60',
  answered: 'border-good/60',
  withdrawn: 'border-dashed border-signal/45 text-ink-muted',
};

// One ask event in the History rail: its D or Q badge (a folded raise "D1–D7" shows its first label, as the design does), who (an agent first, when one acted), when, and the wording.
// On a desktop it takes the revision's look (decisions.html .rev, .revno.ask, .diffs); touch keeps its own.
export function AskHistoryLine({ line }: AskHistoryLineProps) {
  const { touch } = useTouchShell();
  const { verb, before, detail } = wording(line);
  const tone = badgeTone[line.kind] ?? 'border-signal/45';
  return (
    <li
      data-testid={ids.historyLine}
      data-kind={line.kind}
      data-badge={line.badge}
      className={touch ? railEntryClass.touch : railEntryClass.desktop}
    >
      <span
        title={line.badge}
        className={
          touch
            ? `-ml-0.5 grid h-5.5 w-6.5 place-items-center rounded-control border bg-panel font-mono text-[length:var(--text-2xs)] font-semibold ${tone}`
            : `absolute top-0 -left-0.5 grid h-5 w-6.5 place-items-center rounded-[var(--radius-xs)] border bg-panel font-mono text-[length:var(--text-2xs)] leading-none font-semibold ${tone}`
        }
      >
        {line.badge.split('–')[0]}
      </span>
      <div
        className={
          touch ? 'grid grid-cols-[minmax(0,1fr)] gap-1' : 'grid grid-cols-[minmax(0,1fr)] gap-0.5'
        }
      >
        <div className="flex min-h-5 flex-wrap items-center gap-1.5 text-[length:var(--text-sm)]">
          {line.agentName ? (
            <Avatar name={`Agent: ${line.agentName}`} agent />
          ) : (
            <Avatar {...(line.by ?? {})} />
          )}
          <b className="font-medium [overflow-wrap:anywhere]">
            {line.agentName ?? line.by?.name ?? 'Unknown'}
          </b>
          <span className="text-[length:var(--text-xs)] text-ink-muted">{line.atLabel}</span>
        </div>
        <p
          className={`m-0 [overflow-wrap:anywhere] ${touch ? 'text-[length:var(--text-sm)]' : 'text-[length:var(--text-xs)]'}`}
        >
          {verb}
          {detail ? (
            <>
              : {before}
              <b className="font-semibold">{detail}</b>
            </>
          ) : null}
        </p>
      </div>
    </li>
  );
}
