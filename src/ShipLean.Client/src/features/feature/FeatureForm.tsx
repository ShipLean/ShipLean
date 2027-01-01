import type { ReactNode } from 'react';
import { DecisionsSection } from '../asks/DecisionsSection';
import { FeatureAttachmentsRail } from './attachments/FeatureAttachmentsRail';
import { StoriesAndBugs } from './children/StoriesAndBugs';
import { FeatureDropZone } from './drop/FeatureDropZone';
import type { FeatureRegionProps } from './FeatureRegionProps';
import { GoalSection } from './goal/GoalSection';
import { FeatureHistory } from './history/FeatureHistory';
import { FeatureLinksSection } from './links/FeatureLinksSection';
import { FeatureLog } from './log/FeatureLog';
import { MeasureSection } from './measure/MeasureSection';
import { FeatureDesignsSection } from './mockups/FeatureDesignsSection';
import { FeatureMockupsStrip } from './mockups/FeatureMockupsStrip';
import { StatusBand } from './statusBand/StatusBand';
import { FeatureFieldsStrip } from './strip/FeatureFieldsStrip';
import { featureTestIds as ids } from './testIds';
import { FeatureTimelineSection } from '../timeline/FeatureTimelineSection';
import { FeatureDemoSection } from '../featureDemo/FeatureDemoSection';

// The Feature's layout (feature.html): the header, the field strip and the status band across the full width, then the
// main column (Goal, Measure, Decisions, Designs to review, Description, Mock-ups, Links, Stories and bugs, Timeline, Demo, Agent, Log) beside the rail (Attachments, History), all inside the
// drop zone. At 900px and below it is one column, the rail after the main column (SHIP-714 D10); the header the form
// hands in carries the section chips. The work item form owns the draft and Save and hands in its header, banners and
// Description.
export function FeatureForm({
  region,
  header,
  banners,
  description,
  agent,
  retro = null,
}: {
  region: FeatureRegionProps;
  header: ReactNode;
  banners: ReactNode;
  description: ReactNode;
  agent: ReactNode;
  // The Feature's retrospective section (the conductor's retros), after Stories and bugs.
  retro?: ReactNode;
}) {
  return (
    <FeatureDropZone {...region}>
      <div data-testid={ids.form}>
        {header}
        <FeatureFieldsStrip {...region} />
        {banners}
        <StatusBand {...region} />
        <div className="grid grid-cols-[minmax(0,1fr)_20rem] gap-4 p-4 touch:grid-cols-[minmax(0,1fr)] touch:p-3">
          <div
            data-testid={ids.main}
            className="grid grid-cols-[minmax(0,1fr)] content-start gap-6"
          >
            <GoalSection {...region} />
            <MeasureSection {...region} />
            <DecisionsSection item={{ ...region.item, projectKey: region.projectKey }} />
            <FeatureDesignsSection {...region} />
            {description}
            <FeatureMockupsStrip {...region} />
            <FeatureLinksSection {...region} />
            <StoriesAndBugs {...region} />
            <FeatureTimelineSection {...region} />
            <FeatureDemoSection {...region} />
            {retro}
            {agent}
            <FeatureLog {...region} />
          </div>
          <aside
            data-testid={ids.rail}
            aria-label="Attachments and history"
            className="grid grid-cols-[minmax(0,1fr)] content-start gap-4"
          >
            <FeatureAttachmentsRail {...region} />
            <FeatureHistory {...region} />
          </aside>
        </div>
      </div>
    </FeatureDropZone>
  );
}
