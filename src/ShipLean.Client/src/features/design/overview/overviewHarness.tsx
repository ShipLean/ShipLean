import type { DesignSystemDto } from '@shiplean/core/api/design';
import { ToastHost } from '../../../components/ToastHost';
import { SHELL_PROJECT } from '../../../pages/screenshots/shellStub';
import { DesignOverview } from './DesignOverview';

// The Overview body with its own toast host, for the component specs of this folder (no frame, no shell).
export function OverviewHarness({ design }: { design: DesignSystemDto }) {
  return (
    <>
      <DesignOverview project={SHELL_PROJECT} design={design} />
      <ToastHost />
    </>
  );
}
