import { useState } from 'react';
import { DropOverlay, type DropEntry } from '../DropOverlay';

const entryOf = (name: string): DropEntry => ({
  file: new File(['xxxxx'], name, { type: name.endsWith('.png') ? 'image/png' : 'text/plain' }),
  outcome: 'add',
  message: '',
  error: null,
});

// The dialog with entries built in the browser from names (a File can't cross the mount boundary), and the tick's
// changes reported through the page.
export function DropOverlayHarness({
  names,
  offered,
  checked = false,
}: {
  names: string[];
  offered: boolean;
  checked?: boolean;
}) {
  const [tick, setTick] = useState(checked);
  return (
    <>
      <DropOverlay
        itemKey="SHIP-104"
        entries={names.map(entryOf)}
        uploading={false}
        onUpload={() => undefined}
        mockups={{ offered, checked: tick, onChange: setTick }}
        onCancel={() => undefined}
      />
    </>
  );
}
