import type { SprintDemoDto, SprintDemoStatus } from '@shiplean/core/api/demos';
import { showToast } from '../../components/toastStore';
import { useTouchShell } from '../../touch/useTouchShell';
import { useCreateSprintDemo } from './demosApi';
import { DemoStatusBand } from './DemoStatusBand';
import type { DemoBandLook } from './DemoStatusBandProps';

const BAU_NOTE =
  'It runs as a BAU item (Business As Usual: background work that is never on a sprint)';

const LOOKS: Record<SprintDemoStatus, DemoBandLook> = {
  closable: { chip: 'Not closed', tone: 'accent', edge: 'border-l-notice' },
  none: { chip: 'No demo yet', tone: 'accent', edge: 'border-l-notice' },
  requested: { chip: 'Requested', tone: 'accent', edge: 'border-l-notice' },
  working: { chip: 'Working', tone: 'accent', edge: 'border-l-notice' },
  ready: { chip: 'Ready', tone: 'ok', edge: 'border-l-good' },
  failed: { chip: 'Failed', tone: 'danger', edge: 'border-l-alert' },
  blocked: { chip: 'Blocked', tone: 'warn', edge: 'border-l-caution' },
};

function headline(demo: SprintDemoDto): string {
  if (demo.statusMessage !== null) return demo.statusMessage;
  switch (demo.status) {
    case 'closable':
      return 'Close the sprint to make its demo.';
    case 'none':
      return `Make a demo of ${demo.sprintName}.`;
    case 'requested':
      return 'The demo is requested.';
    case 'working':
      return 'An agent is making the demo.';
    case 'ready':
      return `The demo for ${demo.sprintName} is ready.`;
    case 'failed':
      return 'The demo did not arrive.';
    case 'blocked':
      return 'The demo did not start.';
  }
}

// The line under the headline: why Create is off when it is, else what the status needs explaining.
function detail(demo: SprintDemoDto, tokens: boolean): string | null {
  if (!demo.actions.canCreate && demo.actions.createBlockedMessage !== null) {
    return demo.actions.createBlockedMessage;
  }
  if (demo.status === 'closable') {
    return `A demo is a short video of what the sprint finished. It's made by an agent working a BAU item (Business As Usual: background work that is never on a sprint).`;
  }
  if (demo.status === 'none') {
    return `An agent starts a seeded copy of the project, records a walk-through of what this sprint moved, and uploads the video here. ${BAU_NOTE}${tokens ? '.' : ', so it never counts in your velocity.'}`;
  }
  return null;
}

// On a phone the requested label names who asked (SHIP-1810 P2); the desktop band keeps the plain label.
function runLabels(demo: SprintDemoDto, touch: boolean): string[] {
  const { run, video } = demo;
  if (run === null) return [];
  if (demo.status === 'ready') return video === null ? [] : [video.deliveredLabel];
  const labels = [touch ? (run.requestedByLabel ?? run.requestedLabel) : run.requestedLabel];
  if (demo.status === 'working' || demo.status === 'requested') {
    if (run.sessionState !== null) labels.push(`Agent session: ${run.sessionState}`);
    if (run.uploadExpiresLabel !== null) labels.push(run.uploadExpiresLabel);
  }
  return labels;
}

function createLabel(status: SprintDemoStatus): string {
  if (status === 'failed') return 'Create demo again';
  if (status === 'ready') return 'Remake demo';
  return 'Create demo';
}

/** The sprint Demo tab's status band: the sprint's wording, and its Create demo. */
export function SprintDemoStatusBand({ demo, tokens }: { demo: SprintDemoDto; tokens: boolean }) {
  const { touch } = useTouchShell();
  const create = useCreateSprintDemo(demo.sprintId);
  const look = LOOKS[demo.status];
  const note = detail(demo, tokens);
  const labels = runLabels(demo, touch);
  const { actions, run } = demo;
  // On a phone the agent's words leave the message for a block of their own (P5); the desktop keeps the one sentence.
  const said = touch ? demo.agentSaid : null;
  const blocked = !actions.canCreate && actions.createBlockedMessage !== null;
  // A closable sprint's Create stays in place, off, on a phone (P2); the desktop band leaves it out.
  const offButton =
    !actions.canCreate &&
    demo.status !== 'working' &&
    (demo.status === 'closable' ? touch : actions.createBlockedMessage !== null);
  return (
    <DemoStatusBand
      status={demo.status}
      look={look}
      headline={said !== null ? said.message : headline(demo)}
      detail={note}
      labels={labels}
      reason={blocked ? actions.createBlockedMessage : null}
      run={run}
      said={said}
      working={demo.status === 'working'}
      create={
        actions.canCreate
          ? {
              label: createLabel(demo.status),
              busy: create.isPending,
              onClick: () =>
                create.mutate(undefined, {
                  onError: (failure) => showToast(failure.message, { tone: 'danger' }),
                }),
            }
          : null
      }
      blockedLabel={offButton ? 'Create demo' : null}
      createWarning={actions.createWarning}
      analyticsWarning={demo.analyticsWarning}
      notices={demo.notices}
    />
  );
}
