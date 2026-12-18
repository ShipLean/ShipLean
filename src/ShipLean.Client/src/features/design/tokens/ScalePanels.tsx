import type { DesignScaleTokenDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';
import { TokenPanel } from './TokenPanel';

const MAX_SPACE_PX = 96;

const label = (token: DesignScaleTokenDto) =>
  token.px === null ? (token.value ?? 'missing') : `${token.px} px`;

// Bars as wide as the space, drawn at 96 px at most; the number stays true.
export function SpacePanel({ tokens }: { tokens: readonly DesignScaleTokenDto[] }) {
  return (
    <TokenPanel title="Space">
      <ul className="m-0 list-none px-3 py-1">
        {tokens.map((token) => (
          <li
            key={token.token}
            data-testid={designTestIds.spaceRow}
            className="flex min-h-6 items-center gap-2.5 border-b border-edge/50 last:border-b-0"
          >
            <span
              className="h-3 max-w-[50%] rounded-[2px] bg-signal opacity-75"
              style={{ width: `${Math.min(token.px ?? 0, MAX_SPACE_PX) * 2}px` }}
            />
            <span className="ml-auto text-[length:var(--text-xs)] tabular-nums">
              {label(token)}
            </span>
            <code className="text-[length:var(--text-xs)] text-ink-muted">{token.token}</code>
          </li>
        ))}
      </ul>
    </TokenPanel>
  );
}

// Corners of the radius scale, then a tile per shadow; "Shadow: none" when the product has none.
export function RadiusShadowPanel({
  radius,
  shadow,
}: {
  radius: readonly DesignScaleTokenDto[];
  shadow: readonly DesignScaleTokenDto[];
}) {
  return (
    <TokenPanel title="Radius" right={shadow.length === 0 ? 'Shadow: none' : undefined}>
      <div className="flex flex-wrap gap-3 p-3">
        {radius.map((token) => (
          <div
            key={token.token}
            data-testid={designTestIds.radiusRow}
            className="grid min-w-[72px] flex-1 gap-1.5 text-[length:var(--text-xs)] text-ink-muted"
          >
            <i
              className="h-10 border-l-[1.5px] border-t-[1.5px] border-ink-muted"
              style={{ borderTopLeftRadius: token.px === null ? undefined : `${token.px}px` }}
            />
            <span>
              {label(token)}
              <br />
              <code>{token.token}</code>
            </span>
          </div>
        ))}
      </div>
      {shadow.length === 0 ? null : (
        <div className="flex flex-wrap gap-3 border-t border-edge p-3">
          {shadow.map((token) => (
            <div
              key={token.token}
              data-testid={designTestIds.shadowRow}
              className="grid min-w-[96px] flex-1 gap-1.5 text-[length:var(--text-xs)] text-ink-muted"
            >
              <i
                className="h-10 rounded-control bg-panel"
                style={{ boxShadow: token.value ?? undefined }}
              />
              <span>
                {token.value ?? 'missing'}
                <br />
                <code>{token.token}</code>
              </span>
            </div>
          ))}
        </div>
      )}
    </TokenPanel>
  );
}
