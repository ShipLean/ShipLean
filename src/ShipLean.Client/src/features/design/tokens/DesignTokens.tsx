import type { DesignSystemDto } from '@shiplean/core/api/design';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { designTestIds } from '../testIds';
import { ColourRoles } from './ColourRoles';
import { LogoPanel } from './LogoPanel';
import { RadiusShadowPanel, SpacePanel } from './ScalePanels';
import { TypePanel } from './TypePanel';

// The Tokens body: colour roles on the left, then logo, type, space and radius on the right (one column on a phone).
export function DesignTokens({ design }: { project: ProjectDto; design: DesignSystemDto }) {
  const system = design.system;
  if (system === null) return null;
  return (
    <div
      data-testid={designTestIds.tokensBody}
      className="grid min-w-0 grid-cols-[minmax(0,1.75fr)_minmax(0,1fr)] items-start gap-4 p-4 touch:grid-cols-[minmax(0,1fr)] touch:gap-3 touch:p-3"
    >
      <ColourRoles roles={system.roles} />
      <div className="grid min-w-0 gap-4 touch:gap-3">
        <LogoPanel logos={system.logos} roles={system.roles} />
        <TypePanel tokens={system.scales.type} fontBody={system.fontBody} />
        <SpacePanel tokens={system.scales.space} />
        <RadiusShadowPanel radius={system.scales.radius} shadow={system.scales.shadow} />
      </div>
    </div>
  );
}
