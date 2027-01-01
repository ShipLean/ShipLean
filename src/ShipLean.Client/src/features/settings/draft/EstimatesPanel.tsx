import type { EstimateUnit } from '@shiplean/core/api/estimates';
import { settingsTestIds } from '../testIds';
import { Panel } from './Panel';

// A project without sprints has no velocity, capacity or burndown to speak of.
const choices: {
  unit: EstimateUnit;
  testId: string;
  title: string;
  text: string;
  withoutSprints: string;
}[] = [
  {
    unit: 'points',
    testId: settingsTestIds.estimatePoints,
    title: 'Story points',
    text: 'With velocity, capacity and burndown.',
    withoutSprints: 'Stories and bugs are sized in points.',
  },
  {
    unit: 'tokens',
    testId: settingsTestIds.estimateTokens,
    title: 'Tokens',
    text: 'Task estimates add up to Stories, Features and Epics. Sprints have no capacity or velocity.',
    withoutSprints: 'Task estimates add up to Stories, Features and Epics.',
  },
];

/** What the project estimates in. Picking only changes the draft; Save asks before it switches. */
export function EstimatesPanel({
  unit,
  sprintsOn,
  readOnly,
  onPick,
}: {
  unit: EstimateUnit;
  sprintsOn: boolean;
  readOnly: boolean;
  onPick(unit: EstimateUnit): void;
}) {
  return (
    <Panel title="Estimates" testId={settingsTestIds.estimatesPanel}>
      <div role="radiogroup" aria-label="Estimates" className="grid gap-3">
        {choices.map((choice) => (
          <label
            key={choice.unit}
            className="flex items-start gap-2 text-[length:var(--text-sm)] touch:min-h-[var(--touch-target)]"
          >
            <input
              type="radio"
              id={`settings-estimate-${choice.unit}`}
              name="estimate-unit"
              className="mt-1"
              data-testid={choice.testId}
              checked={unit === choice.unit}
              disabled={readOnly}
              onChange={() => onPick(choice.unit)}
            />
            <span className="grid gap-0.5">
              <b className="font-medium text-ink">{choice.title}</b>
              <span className="text-ink-muted">
                {sprintsOn ? choice.text : choice.withoutSprints}
              </span>
            </span>
          </label>
        ))}
      </div>
    </Panel>
  );
}
