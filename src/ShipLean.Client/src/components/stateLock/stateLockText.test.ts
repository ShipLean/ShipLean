import type { StateLockDto, StateLockPhase } from '@shiplean/core/api/workItems';
import { describe, expect, test } from 'vitest';
import {
  lockedNote,
  lockedToast,
  stateLockBarSentence,
  stateLockCardClass,
  stateLockChipText,
  stateLockHeadline,
} from './stateLockText';

const lock = (phase: StateLockPhase): StateLockDto => ({
  agentName: 'Claude',
  phase,
  since: '2026-01-05T14:02:00+00:00',
  sinceLabel: '14:02',
  moveLabel: 'New → Active',
  startedLabel: 'today 14:02',
  sessionId: null,
});

describe('stateLockText', () => {
  test.each<[StateLockPhase, string, string, string]>([
    ['starting', 'Starting Claude', 'Starting Claude on this', 'state-lock-card'],
    ['working', 'Claude is working', 'Claude is working on this', 'state-lock-card'],
    [
      'waiting',
      'Claude needs input',
      'Claude needs input on this',
      'state-lock-card state-lock-card-wait',
    ],
    ['finishing', 'Claude is finishing', 'Claude is finishing this', 'state-lock-card'],
  ])('stateLockText_WhenEachPhase_ShouldReadAsAgreed %s', (phase, chip, headline, card) => {
    expect(stateLockChipText(lock(phase))).toBe(chip);
    expect(stateLockHeadline(lock(phase))).toBe(headline);
    expect(stateLockCardClass(lock(phase))).toBe(card);
    expect(stateLockBarSentence(lock(phase))).toBe(
      phase === 'working' ? 'Claude has been working on this since 14:02.' : `${headline}.`,
    );
    expect(lockedNote(lock(phase))).toBe(
      'Locked while Claude works. Stop the agent to move it yourself.',
    );
    expect(lockedToast('SHIP-141', 'In progress', lock(phase))).toBe(
      'SHIP-141 stays in In progress: Claude has been working on it since 14:02.',
    );
  });

  test('stateLockCardClass_WhenThereIsNoLock_ShouldBeEmpty', () => {
    expect(stateLockCardClass(null)).toBe('');
    expect(stateLockCardClass(undefined)).toBe('');
  });
});
