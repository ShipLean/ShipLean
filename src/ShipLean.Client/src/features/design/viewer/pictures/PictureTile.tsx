import type { MockupScreenDto } from '@shiplean/core/api/design';
import { MockupScreenImage } from '../../MockupScreenImage';
import { designTestIds as ids } from '../../testIds';

/** One screen: its picture in the page's theme, at its own aspect ratio, with its name under it. */
export function PictureTile({ screen, onOpen }: { screen: MockupScreenDto; onOpen: () => void }) {
  return (
    <li data-testid={ids.picture} className="m-0 min-w-0 list-none">
      <button
        type="button"
        data-testid={ids.pictureOpen}
        aria-label={`Open ${screen.name}`}
        onClick={onOpen}
        className="grid w-full cursor-pointer content-start gap-1 border-0 bg-transparent p-0 text-left"
      >
        <MockupScreenImage
          screen={screen}
          className="h-auto w-full rounded-[6px] border border-edge"
        />
        <span className="flex min-w-0 gap-1 text-[length:var(--text-xs)] text-ink-muted">
          <span data-testid={ids.pictureName} title={screen.name} className="min-w-0 truncate">
            {screen.name}
          </span>
          {screen.dark ? <span className="flex-none">light and dark</span> : null}
        </span>
      </button>
    </li>
  );
}
