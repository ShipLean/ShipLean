import { useEffect, useRef } from 'react';
import type { TokenEstimateDto } from '@shiplean/core/api/estimates';
import type { BacklogRowDto } from '@shiplean/core/api/views';
import { ConflictBanner } from '../../../components/ConflictBanner';
import { EstimateInput } from '../../../components/estimate/EstimateInput';
import { EstimateMark } from '../../../components/estimate/EstimateMark';
import { tokensText } from '../../../components/estimate/tokensText';
import { backlogTestIds as ids } from '../testIds';
import { PointsInput } from './PointsInput';
import { useEstimate } from './useEstimate';

// The mark with `own` as the number showing, which may still be saving. The sum stays the one last read, and whether it
// is well over (more than 25 %) is worked out against that number, as EstimateField does.
function Tokens({
  row,
  tokens,
  own,
}: {
  row: BacklogRowDto;
  tokens: TokenEstimateDto;
  own: number | null;
}) {
  const sumOver = own !== null && tokens.childSum !== null && tokens.childSum > own * 1.25;
  return <EstimateMark tokens={{ ...tokens, own, sumOver }} type={row.type?.id ?? 'story'} />;
}

function Read({ row }: { row: BacklogRowDto }) {
  const { points, tokens } = row;
  if (tokens != null) {
    return (
      <span data-testid={ids.points}>
        <Tokens row={row} tokens={tokens} own={tokens.own} />
      </span>
    );
  }
  return points === null ? (
    <span data-testid={ids.points} title="Not estimated" className="font-semibold text-caution">
      ?
    </span>
  ) : (
    <span data-testid={ids.points}>{points}</span>
  );
}

// The points cell of a row. In the lists, click it (or type a digit on the focused row) to estimate in place; Tree mode renders it read-only.
export function PointsCell({ row }: { row: BacklogRowDto }) {
  const estimate = useEstimate(row);
  const button = useRef<HTMLButtonElement>(null);
  const wasEditing = useRef(false);
  useEffect(() => {
    // The field closing on Esc or Enter hands focus back to the cell; a walk or a Tab has moved it on already.
    if (wasEditing.current && !estimate.isEditing && document.activeElement === document.body) {
      button.current?.focus();
    }
    wasEditing.current = estimate.isEditing;
  }, [estimate.isEditing]);

  if (!estimate.editable) return <Read row={row} />;
  const { tokens } = row;
  return (
    <div className="relative inline-block">
      {estimate.isEditing && tokens != null ? (
        <EstimateInput
          start={estimate.seed ?? tokensText(estimate.shown)}
          seeded={estimate.seed !== null}
          label={`Estimate for ${row.key}`}
          onCommit={estimate.commit}
          onCancel={estimate.cancel}
        />
      ) : estimate.isEditing ? (
        <PointsInput
          rowKey={row.key}
          start={estimate.seed ?? (estimate.shown === null ? '' : String(estimate.shown))}
          seeded={estimate.seed !== null}
          onCommit={estimate.commit}
          onCancel={estimate.cancel}
        />
      ) : tokens != null ? (
        // The mark says what the number is in its own tooltip, so the button has none.
        <button
          ref={button}
          type="button"
          data-testid={ids.points}
          tabIndex={-1}
          className="h-[22px] min-w-[34px] cursor-text rounded-control border border-transparent px-[5px] text-right hover:border-edge hover:bg-panel focus-visible:border-edge focus-visible:bg-panel focus-visible:outline-none"
          onClick={estimate.open}
        >
          <Tokens row={row} tokens={tokens} own={estimate.shown} />
        </button>
      ) : (
        <button
          ref={button}
          type="button"
          data-testid={ids.points}
          tabIndex={-1}
          title={
            estimate.shown === null
              ? 'Not estimated: click or type a number'
              : 'Click or type a number'
          }
          className={`h-[22px] min-w-[34px] cursor-text rounded-control border border-transparent px-[5px] text-right font-semibold tabular-nums hover:border-edge hover:bg-panel focus-visible:border-edge focus-visible:bg-panel focus-visible:outline-none ${estimate.shown === null ? 'text-caution' : ''}`}
          onClick={estimate.open}
        >
          {estimate.shown ?? '?'}
        </button>
      )}
      {estimate.conflict ? (
        <div className="absolute right-0 top-full z-20 mt-1 w-96 text-left font-normal">
          <ConflictBanner
            changedBy={`${estimate.conflict.changedBy} (${row.key})`}
            onUseMine={() => void estimate.useMine()}
            onKeepTheirs={estimate.keepTheirs}
          />
        </div>
      ) : null}
    </div>
  );
}
