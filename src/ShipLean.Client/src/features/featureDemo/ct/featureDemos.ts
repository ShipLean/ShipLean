import type { FeatureDemoDto } from '@shiplean/core/api/featureDemos';
import beforeReopenJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-before-reopen.json' with { type: 'json' };
import failedJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-failed.json' with { type: 'json' };
import nestedJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-nested.json' with { type: 'json' };
import noConnectionJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-no-connection.json' with { type: 'json' };
import noneJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-none.json' with { type: 'json' };
import notFinishedJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-not-finished.json' with { type: 'json' };
import readyJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-ready.json' with { type: 'json' };
import remakeFailedJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-remake-failed.json' with { type: 'json' };
import remakingJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-remaking.json' with { type: 'json' };
import requestedJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-requested.json' with { type: 'json' };
import requesterLeftJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-requester-left.json' with { type: 'json' };
import waitingJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-waiting.json' with { type: 'json' };
import workingJson from '../../../../../ShipLean.TestSupport/DtoFixtures/demos/feature-demo-working.json' with { type: 'json' };

const as = (json: unknown) => json as FeatureDemoDto;

/** The contract's fixtures, one per state of the Demo page. */
export const featureDemos = {
  notFinished: as(notFinishedJson),
  none: as(noneJson),
  waiting: as(waitingJson),
  working: as(workingJson),
  failed: as(failedJson),
  beforeReopen: as(beforeReopenJson),
  noConnection: as(noConnectionJson),
  remaking: as(remakingJson),
  requested: as(requestedJson),
  remakeFailed: as(remakeFailedJson),
  requesterLeft: as(requesterLeftJson),
  ready: as(readyJson),
  nested: as(nestedJson),
};

export const DEMO_READS = '**/api/projects/*/work-items/by-key/*/demo';
