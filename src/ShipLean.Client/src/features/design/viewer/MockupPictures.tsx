import type { MockupScreenDto } from '@shiplean/core/api/design';
import { openImageViewer } from '../../../touch/imageViewer';
import { designTestIds } from '../testIds';
import { isDarkTheme } from './pictures/isDarkTheme';
import { PictureTile } from './pictures/PictureTile';

/**
 * The Pictures view: a grid of a Feature's screens in the viewer's theme (two columns on a phone). A press opens the
 * screen large in the image viewer, with next and previous across the screens, each in the theme it was opened in.
 */
export function MockupPictures({
  screens,
  featureKey,
}: {
  screens: MockupScreenDto[];
  featureKey: string;
}) {
  if (screens.length === 0) return null;
  const open = (start: number) => {
    const dark = isDarkTheme();
    const images = screens.map((screen) => {
      const picture = dark && screen.dark ? screen.dark : screen.light;
      return { src: picture.url, alt: screen.name, name: picture.name };
    });
    openImageViewer({ images, start, context: featureKey });
  };
  return (
    <ul
      data-testid={designTestIds.pictures}
      className="m-0 grid grid-cols-[repeat(auto-fill,minmax(220px,1fr))] items-start gap-3 p-0 phone:grid-cols-2"
    >
      {screens.map((screen, index) => (
        <PictureTile key={screen.light.id} screen={screen} onOpen={() => open(index)} />
      ))}
    </ul>
  );
}
