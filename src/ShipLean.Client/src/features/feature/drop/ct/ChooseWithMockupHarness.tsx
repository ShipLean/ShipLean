import type { WorkItemDto } from '@shiplean/core/api/workItems';
import { FeatureDropZone } from '../FeatureDropZone';
import { chooseWithMockupHarnessIds } from './chooseWithMockupHarnessIds';
import { useChooseFiles } from '../dropZoneContext';

function ChooseButton() {
  const choose = useChooseFiles();
  return (
    <button
      type="button"
      data-testid={chooseWithMockupHarnessIds.choose}
      onClick={() => choose({ screenMockup: true })}
    >
      choose with the tick on
    </button>
  );
}

// The drop zone around one button that opens the chooser with the Screen mock-up tick on, as the Feature's mock-up
// buttons will; the Feature page has no such button yet.
export function ChooseWithMockupHarness({ item }: { item: WorkItemDto }) {
  return (
    <FeatureDropZone item={item}>
      <ChooseButton />
    </FeatureDropZone>
  );
}
