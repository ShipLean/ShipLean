import { useRouter } from 'expo-router';
import { View } from 'react-native';
import { links } from '../../links';
import { useTheme } from '../../theme';
import { Segmented } from '../../ui/Segmented';
import { TabRootBar } from '../../ui/TabRootBar';
import { VoiceSendFailedBanner } from '../../voice/after/VoiceSendFailedBanner';
import { useScreenVoice } from '../../voice/VoiceProvider';
import { RetroFeaturesView } from '../features/RetroFeaturesView';
import { useShownRetroSprint } from '../lastTouched';
import { useRetroMembersQuery } from '../queries';
import { retroIds } from '../testIds';
import { useReadRetroWhenSent } from '../useReadRetroWhenSent';
import { retroVoiceSpec } from '../voiceSpec';

export interface SprintlessRetroTabProps {
  projectKey: string;
  projectId: string;
  projectName: string;
}

// The Retro tab of a project without sprints: the Features segment alone, so no sprint is read.
export function SprintlessRetroTab({
  projectKey,
  projectId,
  projectName,
}: SprintlessRetroTabProps) {
  const theme = useTheme();
  const router = useRouter();
  const members = useRetroMembersQuery(projectId);
  useShownRetroSprint(null);
  useReadRetroWhenSent(projectId);

  useScreenVoice(
    retroVoiceSpec({
      sprintsOn: false,
      sprint: null,
      category: null,
      points: [],
      lastTouchedId: null,
      openActions: [],
      proposals: [],
      members: members.data ?? [],
      projectId,
      projectKey,
    }),
  );

  return (
    <>
      <TabRootBar
        projectKey={projectKey}
        title="Retro"
        subtitle={projectName}
        onTilePress={() => router.dismissTo(links.projects())}
      />
      <VoiceSendFailedBanner />
      <View
        style={{
          flexDirection: 'row',
          alignItems: 'center',
          gap: theme.space[2],
          paddingHorizontal: theme.space[4],
          paddingTop: theme.space[2],
        }}
      >
        <Segmented
          options={[{ value: 'features', label: 'Features' }]}
          value="features"
          onChange={() => {}}
          testID={retroIds.segment}
        />
      </View>
      <View style={{ flex: 1 }}>
        <RetroFeaturesView projectId={projectId} sprintsOn={false} />
      </View>
    </>
  );
}
