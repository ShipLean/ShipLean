import { LiveDot, useConnectionState, useProjectRealtime } from '../../../realtime';
import type { FeatureDemoSectionProps } from '../FeatureDemoSectionProps';
import { FeatureDemoSection } from '../FeatureDemoSection';

// The section joined to the project's hub as the shell joins it, so a pushed event reaches its hooks.
export function FeatureDemoSectionHarness(props: FeatureDemoSectionProps) {
  useProjectRealtime('SHIP');
  const connection = useConnectionState();
  return (
    <>
      <LiveDot state={connection} />
      <FeatureDemoSection {...props} />
    </>
  );
}
