import type { FeatureDemoDto } from '@shiplean/core/api/featureDemos';
import { showToast } from '../../components/toastStore';
import { DemoStatusBand } from '../demos/DemoStatusBand';
import { createButton } from './createButton';
import { useCreateFeatureDemo } from './featureDemoApi';
import { FEATURE_DEMO_LOOKS } from './featureDemoLooks';

/** The Demo page's band. The headline, the detail and the button's words and state are the server's. */
export function FeatureDemoBand({
  demo,
  projectId,
  itemKey,
}: {
  demo: FeatureDemoDto;
  projectId: string;
  itemKey: string;
}) {
  const create = useCreateFeatureDemo(projectId, itemKey);
  const { band, actions, status } = demo;
  const { canPress, reason } = createButton(demo);
  // The reason gets a line of its own only when the headline and detail haven't already said it.
  const unsaid = reason !== band.headline && reason !== band.detail ? reason : null;
  return (
    <DemoStatusBand
      status={status}
      look={FEATURE_DEMO_LOOKS[status]}
      headline={band.headline}
      detail={null}
      detailIsReason={false}
      labels={band.detail === null ? [] : [band.detail]}
      reason={unsaid}
      run={demo.run}
      said={null}
      working={status === 'working'}
      create={
        canPress
          ? {
              label: actions.createLabel,
              busy: create.isPending,
              onClick: () =>
                create.mutate(undefined, {
                  onError: (failure) => showToast(failure.message, { tone: 'danger' }),
                }),
            }
          : null
      }
      blockedLabel={reason === null ? null : actions.createLabel}
      createWarning={actions.createWarning}
      analyticsWarning={demo.analyticsWarning}
    />
  );
}
