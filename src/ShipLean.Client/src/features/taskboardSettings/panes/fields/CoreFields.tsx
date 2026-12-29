import type { CardFieldSettingJson } from '@shiplean/core/api/persisted';
import { useRouteEstimateUnit } from '../../../../criteria/estimateUnit';
import { pointsFieldLabel, type CoreField } from '../../../boardSettings/panes/fields/fieldEdits';
import { taskboardSettingsTestIds as ids } from '../../testIds';

const core: { field: CoreField; label: string; testId: string }[] = [
  { field: 'showKey', label: 'Key', testId: ids.fieldsShowKey },
  { field: 'showAssignee', label: 'Assigned to', testId: ids.fieldsShowAssignee },
  { field: 'showTags', label: 'Tags', testId: ids.fieldsShowTags },
  { field: 'showPoints', label: 'Story points', testId: ids.fieldsShowPoints },
  { field: 'showEmptyFields', label: 'Show empty fields', testId: ids.fieldsShowEmpty },
];

/** The fixed fields of a card: each is shown or hidden. Row headers (story, bug) draw no tags. */
export function CoreFields({
  setting,
  readOnly,
  onChange,
}: {
  setting: CardFieldSettingJson;
  readOnly: boolean;
  onChange(next: CardFieldSettingJson): void;
}) {
  const unit = useRouteEstimateUnit();
  return (
    <fieldset
      data-testid={ids.fieldsCore}
      className="m-0 grid gap-1.5 rounded-panel border border-edge p-3"
    >
      <legend className="px-1 text-[length:var(--text-sm)] font-semibold">Core fields</legend>
      {core
        .filter(({ field }) => field !== 'showTags' || setting.type === 'task')
        .map(({ field, label, testId }) => (
          <label
            key={field}
            className="flex items-center gap-2 text-[length:var(--text-sm)] touch:min-h-[var(--touch-target)]"
          >
            <input
              type="checkbox"
              data-testid={testId}
              checked={setting[field]}
              disabled={readOnly}
              onChange={(event) => onChange({ ...setting, [field]: event.target.checked })}
            />
            {field === 'showPoints' ? pointsFieldLabel(unit) : label}
          </label>
        ))}
    </fieldset>
  );
}
