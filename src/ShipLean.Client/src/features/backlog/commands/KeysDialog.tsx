import { useState } from 'react';
import { useMatch } from 'react-router-dom';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { useProjectByKey } from '../../../realtime/useProjectByKey';
import { Dialog } from '../../../components/Dialog';
import { backlogTestIds as ids } from '../testIds';
import { useListCommand } from './listCommands';

type Key = { keys: readonly string[]; label: string };

const keysFor = (estimateLabel: string): readonly Key[] => [
  { keys: ['J', 'K'], label: 'Next, previous row' },
  { keys: ['X'], label: 'Select this row' },
  { keys: ['Esc'], label: 'Clear the selection, or close' },
  { keys: ['Enter'], label: 'Open the item' },
  { keys: ['0-9'], label: estimateLabel },
  { keys: ['N'], label: 'Add below this row' },
  { keys: ['M', '1'], label: 'Move to a sprint' },
  { keys: ['M', 'T'], label: 'Move to the top' },
  { keys: ['M', 'B'], label: 'Move to the bottom' },
  { keys: ['/'], label: 'Search this list' },
  { keys: ['?'], label: 'This list' },
];

// The keyboard shortcuts dialog. It registers the `help` command, which the `?` key and the toolbar button run.
export function KeysDialog() {
  const [open, setOpen] = useState(false);
  useListCommand('help', () => setOpen(true));
  return open ? <Keys onClose={() => setOpen(false)} /> : null;
}

function Keys({ onClose }: { onClose: () => void }) {
  // The screens that mount the dialog don't all have the project at hand, so it is read from the address.
  const key = useMatch('/p/:key/*')?.params.key;
  const unit = useEstimateUnit(useProjectByKey(key).data?.id ?? '');
  const sprintsOn = useSprintsEnabled();
  const keys = keysFor(
    unit === 'tokens' ? 'Start typing an estimate' : 'Start typing points',
  ).filter((entry) => sprintsOn || entry.keys.join() !== 'M,1');
  return (
    <Dialog
      title="Keyboard, on the list"
      onClose={onClose}
      onBackdropClick={onClose}
      testId={ids.keysDialog}
      footer={
        <span className="text-[length:var(--text-xs)] text-ink-muted">
          These only fire when the list has focus, never while you type in a field.
        </span>
      }
    >
      <dl className="m-0 grid gap-1.5">
        {keys.map(({ keys, label }) => (
          <div key={label} className="flex items-center justify-between gap-4">
            <dt className="text-ink">{label}</dt>
            <dd className="m-0 flex gap-1">
              {keys.map((key) => (
                <kbd
                  key={key}
                  className="rounded-control border border-edge bg-canvas px-1.5 font-mono text-[length:var(--text-xs)] text-ink-muted"
                >
                  {key}
                </kbd>
              ))}
            </dd>
          </div>
        ))}
      </dl>
    </Dialog>
  );
}
