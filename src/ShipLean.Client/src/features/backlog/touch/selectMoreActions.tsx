import { useMemo } from 'react';
import { useMatch } from 'react-router-dom';
import type { BacklogReviewDto } from '@shiplean/core/api/backlogWrites';
import { useEstimateUnit } from '../../../components/estimate/useEstimateUnit';
import type { SheetAction } from '../../../touch/ActionSheet';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { useProjectByKey } from '../../../realtime/useProjectByKey';
import type { CheckQueue } from '../strip/useCheckQueue';
import { estimateIcon, selectIcon } from '../toolbar/moreIcons';
import { useTouchSelectMode } from './selectMode';

/**
 * The two rows ⋯ More gains at touch for a mode that has a selection (List, Planning): Select, and Estimate what has no
 * points (in a token project: what isn't estimated), which opens the not-estimated queue and is left out while no row is unestimated.
 */
export function useSelectMoreActions(
  queue: CheckQueue,
  review: BacklogReviewDto | null,
): SheetAction[] {
  const { selecting, start } = useTouchSelectMode();
  // The screens that use this don't pass the project, so it is read from the address, as KeysDialog does.
  const key = useMatch('/p/:key/*')?.params.key;
  const tokens = useEstimateUnit(useProjectByKey(key).data?.id ?? '') === 'tokens';
  const unestimated = useMemo(
    () => review?.checks.find((check) => check.id === 'unestimated')?.itemIds ?? [],
    [review],
  );
  const count = unestimated.length;
  const sprintsOn = useSprintsEnabled();
  return useMemo(
    () => [
      {
        id: 'select',
        label: 'Select',
        icon: selectIcon,
        hint: sprintsOn
          ? `Then change state, ${tokens ? 'estimate' : 'points'} or sprint for many at once`
          : `Then change state or ${tokens ? 'estimate' : 'points'} for many at once`,
        onSelect: start,
        disabled: selecting,
      },
      ...(count === 0
        ? []
        : [
            {
              id: 'estimate-unpointed',
              label: tokens ? "Estimate what isn't estimated" : 'Estimate what has no points',
              icon: estimateIcon,
              detail: count,
              onSelect: () => queue.open('unestimated', unestimated),
            },
          ]),
    ],
    [selecting, start, queue, count, unestimated, tokens, sprintsOn],
  );
}
