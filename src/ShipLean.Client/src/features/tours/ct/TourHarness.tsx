import { useEffect, useState } from 'react';
import { Link, Route, Routes, useLocation } from 'react-router-dom';
import { Shell } from '../../../Shell';
import { TourRegistryContext } from '../registry';
import { requestReplay, subscribeDecision, subscribeReplay } from '../tourStore';
import type { TourDefinition, TourStep } from '../types';
import { useTours } from '../useTours';
import { tourHarnessIds as ids } from './harnessIds';

const step = (target: string, title: string): TourStep => ({ target, title, body: `${title}.` });

export const harnessTours: readonly TourDefinition[] = [
  {
    id: 'harness-one',
    version: 1,
    screen: 'storiesBacklog',
    steps: [step(ids.targetA, 'One, first step'), step(ids.targetB, 'One, second step')],
  },
  {
    id: 'harness-two',
    version: 1,
    screen: 'storiesBacklog',
    steps: [step(ids.targetA, 'Two, only step')],
  },
  {
    id: 'harness-missing',
    version: 1,
    screen: 'storiesBacklog',
    steps: [step(ids.missing, 'Missing, only step')],
  },
];

// Where the router is: component specs run on a memory router, so the page's URL says nothing.
function Location() {
  const { pathname, search } = useLocation();
  return <span data-testid={ids.location}>{pathname + search}</span>;
}

function TourProbe() {
  const { search } = useLocation();
  const [ready, setReady] = useState(false);
  const [replays, setReplays] = useState(0);
  const [decision, setDecision] = useState('');
  // Declared before useTours, so both are listening by the time it decides.
  useEffect(() => subscribeReplay(() => setReplays((count) => count + 1)), []);
  useEffect(() => subscribeDecision((_screen, tourId) => setDecision(tourId ?? 'none')), []);
  useTours('storiesBacklog', ready);
  const withoutItem = new URLSearchParams(search);
  withoutItem.delete('item');
  return (
    <div className="flex flex-col items-start gap-3 p-4">
      <Location />
      <div data-testid={ids.targetA}>Target A</div>
      <div data-testid={ids.targetB}>Target B</div>
      <button type="button" data-testid={ids.ready} onClick={() => setReady((value) => !value)}>
        Ready: {String(ready)}
      </button>
      <button
        type="button"
        data-testid={ids.replay}
        onClick={() => requestReplay('storiesBacklog')}
      >
        Replay
      </button>
      <span data-testid={ids.replays}>{replays}</span>
      <span data-testid={ids.decision}>{decision}</span>
      <Link data-testid={ids.closeItem} to={{ search: withoutItem.toString() }}>
        Close item
      </Link>
    </div>
  );
}

// The shell as AppRoutes mounts it, with the harness's own tours and a tour screen on the Stories backlog.
export function TourHarness() {
  return (
    <TourRegistryContext value={harnessTours}>
      <Routes>
        <Route element={<Shell />}>
          <Route path="/p/:key/backlogs/stories" element={<TourProbe />} />
          <Route path="*" element={<Location />} />
        </Route>
      </Routes>
    </TourRegistryContext>
  );
}
