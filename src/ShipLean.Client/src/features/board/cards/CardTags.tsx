import type { CardTagDto } from '@shiplean/core/api/views';
import { boardTestIds as ids } from '../testIds';
import { tagStyle } from './cardStyle';

// The tag's pill. A tag wider than the card is cut with an ellipsis, and the title holds all of it. The picked mark
// is an inset ring, so it adds no pixel to the pill.
const PILL =
  'block h-4 max-w-full min-w-0 overflow-hidden rounded-[var(--radius-xs)] px-1.5 text-[length:var(--text-2xs)] leading-4 font-medium text-ellipsis whitespace-nowrap text-ink';
const PICKED = 'bg-[var(--color-accent-soft)] shadow-[inset_0_0_0_1px_var(--color-accent)]';

// The card's tags in the board's tag colours. With `onTagClick` each is a button that turns the tag on or off in the
// filter; without it (a phone, a settings preview) it is text. `picked` holds the picked tags in lower case.
export function CardTags({
  tags,
  picked,
  onTagClick,
}: {
  tags: CardTagDto[];
  picked?: ReadonlySet<string>;
  onTagClick?: (name: string) => void;
}) {
  return (
    <>
      {tags.map((tag) => {
        // The server matches and counts trimmed names: so does the card, though it shows the name as stored.
        const name = tag.name.trim();
        const isPicked = picked?.has(name.toLowerCase()) ?? false;
        const common = {
          'data-testid': ids.cardTag,
          'data-colour': tag.colour ?? 'none',
          // A picked tag takes the accent over the tag's own colour.
          style: isPicked ? undefined : tagStyle(tag.colour),
        };
        return onTagClick ? (
          <button
            key={tag.name}
            type="button"
            {...common}
            title={`Filter by ${name}`}
            aria-pressed={isPicked}
            onClick={() => onTagClick(name)}
            className={`${PILL} cursor-pointer hover:shadow-[0_0_0_1px_var(--color-accent)] ${isPicked ? PICKED : ''}`}
          >
            {tag.name}
          </button>
        ) : (
          <span
            key={tag.name}
            {...common}
            title={tag.name}
            className={`${PILL} ${isPicked ? PICKED : ''}`}
          >
            {tag.name}
          </span>
        );
      })}
    </>
  );
}
