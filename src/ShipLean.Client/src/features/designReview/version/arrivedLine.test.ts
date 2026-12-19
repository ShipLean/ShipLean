import { describe, expect, it } from 'vitest';
import { arrivedLine } from './arrivedLine';

const mei = { name: 'Mei', newer: false };
const meiNewer = { name: 'Mei', newer: true };

describe('arrivedLine', () => {
  it.each([
    ['resolved only, one', 1, 0, [], 0, 'Claude Code resolved 1 comment.'],
    ['resolved only, several', 3, 0, [], 0, 'Claude Code resolved 3 comments.'],
    ['question only, one', 0, 1, [], 0, 'Claude Code has a question on 1.'],
    ['question only, several', 0, 2, [], 0, 'Claude Code has a question on 2.'],
    [
      'resolved plus question',
      2,
      1,
      [],
      0,
      'Claude Code resolved 2 comments and has a question on 1.',
    ],
    [
      'one resolved plus question',
      1,
      2,
      [],
      0,
      'Claude Code resolved 1 comment and has a question on 2.',
    ],
    ['one sent outdated', 0, 0, [mei], 1, 'Mei’s comment is about text that’s gone.'],
    ['one unsent outdated', 0, 0, [meiNewer], 1, 'Mei’s newer comment is about text that’s gone.'],
    ['two outdated', 0, 0, [mei, meiNewer], 2, '2 comments are about text that’s gone.'],
    ['one outdated not in the read', 0, 0, [], 1, '1 comment is about text that’s gone.'],
    ['two outdated, one not in the read', 0, 0, [mei], 2, '2 comments are about text that’s gone.'],
    [
      'the mock-up sentence',
      2,
      1,
      [meiNewer],
      1,
      'Claude Code resolved 2 comments and has a question on 1. Mei’s newer comment is about text that’s gone.',
    ],
    ['all zero', 0, 0, [], 0, ''],
  ] as const)('%s', (_name, resolved, questions, outdated, outdatedCount, expected) => {
    expect(arrivedLine('Claude Code', resolved, questions, outdated, outdatedCount)).toBe(expected);
  });
});
