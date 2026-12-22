import { createContext, useContext } from 'react';

export interface ChooseOptions {
  /** Opens the dialog with the Screen mock-up tick on. */
  screenMockup?: boolean;
  /** Opens the dialog with the design tick on. */
  design?: boolean;
}

/** Opens the drop zone's file chooser, so "+ Attach" is checked exactly like a drop. */
export const DropZoneContext = createContext<((options?: ChooseOptions) => void) | null>(null);

export function useChooseFiles(): (options?: ChooseOptions) => void {
  const choose = useChooseFilesIfPresent();
  if (choose === null)
    throw new Error('useChooseFiles must be called inside the Feature drop zone.');
  return choose;
}

/** The drop zone's chooser when this list sits on a Feature page, or null on every other work item. */
export function useChooseFilesIfPresent(): ((options?: ChooseOptions) => void) | null {
  return useContext(DropZoneContext);
}
