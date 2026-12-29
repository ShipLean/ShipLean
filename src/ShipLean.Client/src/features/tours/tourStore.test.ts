import { expect, test, vi } from 'vitest';
import {
  isTourRunning,
  reportTourDecision,
  requestReplay,
  setTourRunning,
  subscribeDecision,
  subscribeReplay,
} from './tourStore';

test('requestReplay_WhenSubscribed_ShouldReachEverySubscriberUntilUnsubscribed', () => {
  const first = vi.fn();
  const second = vi.fn();
  const stopFirst = subscribeReplay(first);
  const stopSecond = subscribeReplay(second);

  requestReplay('sprints');
  stopFirst();
  requestReplay('storiesBacklog');
  stopSecond();

  expect(first.mock.calls).toEqual([['sprints']]);
  expect(second.mock.calls).toEqual([['sprints'], ['storiesBacklog']]);
});

test('reportTourDecision_WhenSubscribed_ShouldReachEverySubscriberUntilUnsubscribed', () => {
  const first = vi.fn();
  const second = vi.fn();
  const stopFirst = subscribeDecision(first);
  const stopSecond = subscribeDecision(second);

  reportTourDecision('sprints', 'board');
  stopFirst();
  reportTourDecision('storiesBacklog', null);
  stopSecond();

  expect(first.mock.calls).toEqual([['sprints', 'board']]);
  expect(second.mock.calls).toEqual([
    ['sprints', 'board'],
    ['storiesBacklog', null],
  ]);
});

test('setTourRunning_ShouldRoundTrip', () => {
  expect(isTourRunning()).toBe(false);
  setTourRunning(true);
  expect(isTourRunning()).toBe(true);
  setTourRunning(false);
  expect(isTourRunning()).toBe(false);
});
