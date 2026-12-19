import { useState } from 'react';
import { DropOverlay, type DropEntry } from '../DropOverlay';

const entryOf = (name: string): DropEntry => ({
  file: new File(['xxxxx'], name, {
    type: name.endsWith('.png') ? 'image/png' : name.endsWith('.html') ? 'text/html' : 'text/plain',
  }),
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
  designOffered = false,
  designChecked = false,
}: {
  names: string[];
  offered: boolean;
  checked?: boolean;
  designOffered?: boolean;
  designChecked?: boolean;
}) {
  const [tick, setTick] = useState(checked);
  const [designTick, setDesignTick] = useState(designChecked);
  return (
    <>
      <DropOverlay
        itemKey="SHIP-104"
        entries={names.map(entryOf)}
        uploading={false}
        onUpload={() => undefined}
        mockups={{ offered, checked: tick, onChange: setTick }}
        designs={{ offered: designOffered, checked: designTick, onChange: setDesignTick }}
        onCancel={() => undefined}
      />
    </>
  );
}
