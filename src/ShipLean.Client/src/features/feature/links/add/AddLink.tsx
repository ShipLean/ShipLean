import { useState, type ReactNode } from 'react';
import { useTouchShell } from '../../../../touch/useTouchShell';
import type { FeatureRegionProps } from '../../FeatureRegionProps';
import { featureTestIds as ids } from '../../testIds';
import { AddLinkForm } from './AddLinkForm';

// The Links heading and + Add link, which opens the form above the groups. The link saves straight away, so the root
// has no draft to touch. On desktop the button sits on the right of the heading (the mock-up's `.sec-h`), so the root
// holds the heading too; at touch the heading stands alone and the button is a full-width row under it.
export function AddLink({ item, heading }: FeatureRegionProps & { heading: ReactNode }) {
  const [open, setOpen] = useState(false);
  const { touch } = useTouchShell();
  const form = open ? (
    <AddLinkForm
      workItemId={item.id}
      projectId={item.projectId}
      itemKey={item.key}
      onClose={() => setOpen(false)}
    />
  ) : null;
  if (!touch)
    return (
      <div data-testid={ids.addLink} data-work-item-key={item.key} className="grid gap-2">
        <header className="flex items-center gap-2">
          {heading}
          {open ? null : (
            <button
              type="button"
              data-testid={ids.addLinkOpen}
              className="ml-auto h-[22px] shrink-0 rounded-control border border-edge bg-panel px-[7px] text-[length:var(--text-xs)] font-medium text-ink hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal"
              onClick={() => setOpen(true)}
            >
              + Add link
            </button>
          )}
        </header>
        {form}
      </div>
    );
  return (
    <>
      <header className="flex items-center gap-2">{heading}</header>
      <div data-testid={ids.addLink} data-work-item-key={item.key} className="grid gap-2">
        {form ?? (
          <button
            type="button"
            data-testid={ids.addLinkOpen}
            className="h-7 w-fit rounded-control border border-edge bg-panel px-3 text-[length:var(--text-sm)] font-medium text-ink hover:bg-signal-soft focus-visible:outline-2 focus-visible:outline-signal touch:h-10 touch:w-full"
            onClick={() => setOpen(true)}
          >
            + Add link
          </button>
        )}
      </div>
    </>
  );
}
