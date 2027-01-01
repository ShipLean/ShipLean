import { Link, useLocation } from 'react-router-dom';
import { Chip } from '../../components/Chip';
import { TypeIcon } from '../../components/TypeIcon';
import { useTouchShell } from '../../touch/useTouchShell';
import { DemoCreateWarning } from './DemoCreateWarning';
import type { DemoStatusBandProps } from './DemoStatusBandProps';
import { demosTestIds as ids } from './testIds';

const buttonClass =
  'h-7 rounded-control bg-signal px-3 text-[length:var(--text-sm)] font-semibold whitespace-nowrap text-signal-ink hover:brightness-[1.08] disabled:cursor-not-allowed disabled:opacity-50 disabled:hover:brightness-100 touch:order-5 touch:col-span-2 touch:h-[var(--touch-target)] touch:w-full';

/**
 * A demo's status band, for a sprint or a Feature: the status chip, what it means, the run's labels with the BAU item's
 * link, and Create demo. Every word on it is handed in.
 * On a phone it stacks (SHIP-1810 P2): the chip with the Working pulse at its right, the message, the line under it, what the
 * agent said when its session ended (P5), the BAU item as its own row with its type icon and title, then the action across
 * the width; a disabled action keeps its place, the line above says why.
 * A demo that could not read the analytics gets the server's warning on a line of its own: under the row on the desktop,
 * under the message on a phone.
 * What the server says the video leaves out or came without follows it the same way, each notice with its lines as a list.
 */
export function DemoStatusBand({
  status,
  look,
  headline,
  detail,
  labels,
  reason,
  run,
  said,
  working,
  create,
  blockedLabel,
  createWarning,
  analyticsWarning,
  notices,
}: DemoStatusBandProps) {
  const { touch } = useTouchShell();
  const { pathname } = useLocation();
  const labelLine = labels.join(' · ');
  const reasonTestId = (line: string) => (line === reason ? ids.demoCreateReason : undefined);
  const unsaid = reason !== null && ![headline, detail, labelLine].includes(reason) ? reason : null;
  return (
    <div
      data-testid={ids.demoStatusBand}
      data-status={status}
      className={`flex flex-wrap items-center gap-3 rounded-panel border border-l-[3px] border-edge bg-panel px-3 py-2 touch:grid touch:grid-cols-[minmax(0,1fr)_auto] touch:justify-items-start touch:gap-2 ${look.edge}`}
    >
      <Chip tone={look.tone}>{look.chip}</Chip>
      <div className="grid min-w-60 flex-1 gap-0.5 text-[length:var(--text-sm)] [overflow-wrap:anywhere] touch:contents">
        <b
          data-testid={ids.demoStatusMessage}
          className="text-[length:var(--text-base)] touch:order-1 touch:col-span-2"
        >
          {headline}
        </b>
        {detail !== null && (
          <span
            data-testid={reasonTestId(detail)}
            className="text-ink-muted touch:order-2 touch:col-span-2"
          >
            {detail}
          </span>
        )}
        {(labels.length > 0 || run !== null) && (
          <span className="flex flex-wrap items-center gap-x-2 text-ink-muted touch:contents">
            {labels.length > 0 && (
              <span
                data-testid={reasonTestId(labelLine)}
                className="touch:order-2 touch:col-span-2"
              >
                {labelLine}
              </span>
            )}
            {run !== null && (
              <Link
                data-testid={ids.demoItemLink}
                to={run.itemUrl}
                state={{ backTo: pathname, backLabel: 'Demo' }}
                className="text-signal touch:order-4 touch:col-span-2 touch:flex touch:min-h-[var(--touch-target)] touch:w-full touch:items-center touch:justify-between touch:gap-2 touch:font-mono touch:text-ink"
              >
                {touch ? (
                  <span className="flex min-w-0 items-center gap-2">
                    <TypeIcon type={run.itemType} />
                    <span className="flex-none">{run.itemKey}</span>
                    <span className="truncate text-ink-muted">{run.itemTitle}</span>
                  </span>
                ) : (
                  run.itemKey
                )}
                {touch && (
                  <span aria-hidden="true" className="text-ink-muted">
                    ›
                  </span>
                )}
              </Link>
            )}
          </span>
        )}
        {unsaid !== null && (
          <span
            data-testid={ids.demoCreateReason}
            className="text-ink-muted touch:order-2 touch:col-span-2"
          >
            {unsaid}
          </span>
        )}
        {said !== null && (
          <blockquote
            data-testid={ids.demoAgentSaid}
            className="m-0 rounded-r-control border-l-[3px] border-edge bg-sunken px-2.5 py-1.5 text-ink [overflow-wrap:anywhere] touch:order-3 touch:col-span-2 touch:w-full"
          >
            <span className="block font-semibold text-ink-muted">It said</span>
            {said.text}
          </blockquote>
        )}
      </div>
      {working && (
        <span
          aria-hidden="true"
          className="size-2 shrink-0 animate-pulse rounded-full bg-notice motion-reduce:animate-none touch:col-start-2 touch:row-start-1 touch:self-center"
        />
      )}
      {create !== null ? (
        <button
          type="button"
          data-testid={ids.demoCreate}
          disabled={create.busy}
          aria-busy={create.busy}
          className={buttonClass}
          onClick={create.onClick}
        >
          {create.label}
        </button>
      ) : (
        blockedLabel !== null && (
          <button
            type="button"
            data-testid={ids.demoCreateBlocked}
            disabled
            className={buttonClass}
          >
            {blockedLabel}
          </button>
        )
      )}
      <DemoCreateWarning warning={createWarning} />
      {analyticsWarning !== null && (
        <p
          data-testid={ids.demoAnalyticsWarning}
          className="m-0 basis-full text-[length:var(--text-sm)] text-caution [overflow-wrap:anywhere] touch:order-1 touch:col-span-2"
        >
          {analyticsWarning}
        </p>
      )}
      {notices.map((notice) => (
        <div
          key={notice.text}
          data-testid={ids.demoNotice}
          className="basis-full text-[length:var(--text-sm)] text-caution [overflow-wrap:anywhere] touch:order-1 touch:col-span-2"
        >
          <p className="m-0">{notice.text}</p>
          {notice.lines.length > 0 && (
            <ul className="m-0 list-disc pl-[18px]">
              {notice.lines.map((line, index) => (
                <li key={`${index} ${line}`} data-testid={ids.demoNoticeLine}>
                  {line}
                </li>
              ))}
            </ul>
          )}
        </div>
      ))}
    </div>
  );
}
