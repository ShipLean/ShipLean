import { useEstimateUnit } from '../../../../components/estimate/useEstimateUnit';
import { SettingsDraftHarness } from './SettingsDraftHarness';
import type { ProjectRole } from '@shiplean/core/api/projects';
import { PROJECT_ID } from './projectDto';

// The settings page beside a screen that reads the unit from the projects list, so a spec sees it change.
export function EstimateUnitHarness({ role = 'admin' }: { role?: ProjectRole }) {
  const unit = useEstimateUnit(PROJECT_ID);
  return (
    <>
      <span className="sr-only" data-testid="harness-unit">
        {unit}
      </span>
      <SettingsDraftHarness role={role} />
    </>
  );
}
