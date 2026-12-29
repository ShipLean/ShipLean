import type { StateLockDto } from '@shiplean/core/api/workItems';
import './stateLock.css';

// What a locked state says and how its card looks. The stylesheet comes with this file, so a screen that only takes the
// card class still gets it.

/** The words on the chip. */
export function stateLockChipText({ agentName, phase }: StateLockDto): string {
  switch (phase) {
    case 'starting':
      return `Starting ${agentName}`;
    case 'working':
      return `${agentName} is working`;
    case 'waiting':
      return `${agentName} needs input`;
    case 'finishing':
      return `${agentName} is finishing`;
  }
}

/** Who is doing what to this item: the first line of the tooltip, and of the bar before the time. */
export function stateLockHeadline({ agentName, phase }: StateLockDto): string {
  switch (phase) {
    case 'starting':
      return `Starting ${agentName} on this`;
    case 'working':
      return `${agentName} is working on this`;
    case 'waiting':
      return `${agentName} needs input on this`;
    case 'finishing':
      return `${agentName} is finishing this`;
  }
}

/** The classes of a locked card: a soft pulse round it, none while the agent waits for a person. Empty without a lock. */
export function stateLockCardClass(lock: StateLockDto | null | undefined): string {
  if (!lock) return '';
  return lock.phase === 'waiting' ? 'state-lock-card state-lock-card-wait' : 'state-lock-card';
}

/** Why the state menu is off. */
export function lockedNote({ agentName }: StateLockDto): string {
  return `Locked while ${agentName} works. Stop the agent to move it yourself.`;
}

/** Why a card went back. */
export function lockedToast(
  key: string,
  stateName: string,
  { agentName, sinceLabel }: StateLockDto,
): string {
  return `${key} stays in ${stateName}: ${agentName} is working on it since ${sinceLabel}.`;
}
