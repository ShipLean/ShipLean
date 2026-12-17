import type { MockupScreenDto } from '@shiplean/core/api/design';
import { designTestIds } from '../testIds';

// TODO: replaced by the pictures viewer (grid, theme pairs, open full size).
export function MockupPictures({ screens }: { screens: MockupScreenDto[]; featureKey: string }) {
  return (
    <ul data-testid={designTestIds.pictures} className="m-0 list-none p-0">
      {screens.map((screen) => (
        <li key={screen.light.id} data-testid={designTestIds.picture}>
          <span data-testid={designTestIds.pictureName}>{screen.name}</span>
        </li>
      ))}
    </ul>
  );
}
