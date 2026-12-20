import { useState } from 'react';
import { showToast } from '../../../components/toastStore';
import { useSetRitualEnabled } from '../ritualQueries';
import { ritualsTestIds } from '../testIds';

export interface RitualSwitchProps {
  project: { id: string };
  ritualId: string;
  name: string;
  enabled: boolean;
  canManage: boolean;
}

// A ritual's on/off switch (design/screens/rituals.light.png, ritual.light.png): in a row of the list and in the page's bar.
// An admin gets a switch that shows the new value at once and goes back, with the server's message in a toast, when the save
// fails. A second change while one is saving is ignored (the switch is busy, not disabled, so the keyboard keeps its place).
// Once its own save is done the value from the props wins again, so a teammate's change shows. A member sees the word On or Off.
export function RitualSwitch({ project, ritualId, name, enabled, canManage }: RitualSwitchProps) {
  const label = `Run ${name}`;
  if (!canManage) {
    return (
      <span
        data-testid={ritualsTestIds.ritualSwitch}
        className="text-[length:var(--text-sm)] whitespace-nowrap text-ink-muted"
      >
        <span className="sr-only">{`${label}: `}</span>
        {enabled ? 'On' : 'Off'}
      </span>
    );
  }
  return <Switch project={project} ritualId={ritualId} label={label} enabled={enabled} />;
}

function Switch({
  project,
  ritualId,
  label,
  enabled,
}: {
  project: { id: string };
  ritualId: string;
  label: string;
  enabled: boolean;
}) {
  const save = useSetRitualEnabled(project.id, ritualId);
  // What the person chose, while that save is open.
  const [chosen, setChosen] = useState<boolean | null>(null);
  const saving = chosen !== null;
  const checked = chosen ?? enabled;

  const change = (next: boolean) => {
    if (saving) return;
    setChosen(next);
    save.mutate(next, {
      onError: (failure) => showToast(failure.message, { tone: 'danger' }),
      onSettled: () => setChosen(null),
    });
  };

  return (
    // The wrapper stops the click so a row that opens on click doesn't open.
    <span
      className="relative inline-block h-[18px] w-8 flex-none align-middle"
      onClick={(event) => event.stopPropagation()}
    >
      <input
        type="checkbox"
        role="switch"
        data-testid={ritualsTestIds.ritualSwitch}
        aria-label={label}
        aria-busy={saving}
        checked={checked}
        onChange={(event) => change(event.target.checked)}
        // 32 px to touch on a phone: the box grows past the drawn switch.
        className="peer absolute inset-0 z-[1] m-0 h-full w-full cursor-pointer opacity-0 touch:-inset-y-[7px] touch:-inset-x-[4px] touch:h-[var(--touch-target)] touch:w-[calc(100%+8px)]"
      />
      <i
        aria-hidden="true"
        className="absolute inset-0 rounded-full bg-ink-muted opacity-55 transition-colors peer-checked:bg-signal peer-checked:opacity-100 peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-focus-visible:outline-signal after:absolute after:top-0.5 after:left-0.5 after:size-3.5 after:rounded-full after:bg-white after:transition-[left] after:content-[''] peer-checked:after:left-4"
      />
    </span>
  );
}
