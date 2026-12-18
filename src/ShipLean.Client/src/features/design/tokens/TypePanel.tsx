import type { DesignScaleTokenDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';
import { TokenPanel } from './TokenPanel';

const MAX_TYPE_PX = 64;

// The first family of a font stack, without quotes. The font itself is never loaded: the browser uses it only when installed.
function firstFamily(stack: string | null): string | null {
  const first = stack?.split(',')[0]?.replaceAll(/["']/g, '').trim();
  return first === undefined || first === '' ? null : first;
}

// One row per type token, largest first, in the product's body font at its real size (drawn at 64 px at most).
export function TypePanel({
  tokens,
  fontBody,
}: {
  tokens: readonly DesignScaleTokenDto[];
  fontBody: string | null;
}) {
  const family = firstFamily(fontBody);
  const rows = [...tokens].sort((a, b) => (b.px ?? -1) - (a.px ?? -1));
  return (
    <TokenPanel title="Type" right={family ?? undefined}>
      <ul className="m-0 list-none px-3 py-1">
        {rows.map((row) => (
          <li
            key={row.token}
            data-testid={designTestIds.typeRow}
            className="flex min-h-[30px] items-center gap-2.5 border-b border-edge/50 last:border-b-0"
          >
            <span
              className="min-w-0 overflow-hidden whitespace-nowrap"
              style={{
                fontFamily: family === null ? undefined : `"${family}", sans-serif`,
                fontSize: row.px === null ? undefined : `${Math.min(row.px, MAX_TYPE_PX)}px`,
              }}
            >
              The quick brown fox
            </span>
            <span className="ml-auto whitespace-nowrap text-[length:var(--text-xs)] tabular-nums">
              {row.px === null ? (row.value ?? 'missing') : `${row.px} px`}
            </span>
            <code className="whitespace-nowrap text-[length:var(--text-xs)] text-ink-muted">
              {row.token}
            </code>
          </li>
        ))}
      </ul>
      {family === null ? null : (
        <p className="m-0 border-t border-edge px-3 py-2 text-[length:var(--text-xs)] text-ink-muted">
          Shown in {family} if it’s installed here.
        </p>
      )}
    </TokenPanel>
  );
}
