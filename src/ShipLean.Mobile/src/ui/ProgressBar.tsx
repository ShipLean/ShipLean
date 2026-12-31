import type { RollupCountDto } from '@shiplean/core/api/views';
import { View } from 'react-native';
import { useTheme } from '../theme';
import { layout } from './layout';
import { countStoryLevelUnder } from './progress';
import { primitiveIds } from './testIds';

export interface ProgressBarProps {
  rollups: RollupCountDto[];
  // Off for a project without sprints: the second segment is then the work in progress.
  sprintsOn?: boolean;
}

const percent = (part: number, total: number): `${number}%` => `${(part / total) * 100}%`;

// The backlog's progress line (app.css .progress): story-level work done, then open work in the current sprint,
// then in another sprint; the rest of the track is open work in no sprint. Without sprints it is done, in progress,
// then the track for work not started, as on the web.
export function ProgressBar({ rollups, sprintsOn = true }: ProgressBarProps) {
  const theme = useTheme();
  const { colors } = theme;
  const { closed, current, other, inProgress, total } = countStoryLevelUnder(rollups);
  const segment = (testID: string, count: number, color: string) =>
    count > 0 ? (
      <View
        testID={testID}
        style={{ width: percent(count, total), height: '100%', backgroundColor: color }}
      />
    ) : null;
  return (
    <View
      testID={primitiveIds.progressBar}
      accessibilityRole="progressbar"
      accessibilityValue={{ min: 0, max: total, now: closed }}
      // Without sprints no legend says how much is in progress, so the bar says it, in the web's words.
      accessible={sprintsOn ? undefined : true}
      accessibilityLabel={
        sprintsOn
          ? undefined
          : `${closed} done and ${inProgress} in progress of ${total} stories and bugs`
      }
      style={{
        flexDirection: 'row',
        height: layout.progress,
        borderRadius: theme.radius.xs,
        overflow: 'hidden',
        backgroundColor: colors.surface2,
      }}
    >
      {segment(primitiveIds.progressDone, closed, colors.ok)}
      {sprintsOn ? (
        <>
          {segment(primitiveIds.progressCurrent, current, colors.progressCurrentSprint)}
          {segment(primitiveIds.progressOther, other, colors.progressOtherSprint)}
        </>
      ) : (
        segment(primitiveIds.progressStarted, inProgress, theme.stateCategory.inProgress)
      )}
    </View>
  );
}
