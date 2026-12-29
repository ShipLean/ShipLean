import { useQuery } from '@tanstack/react-query';
import { useCallback, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import type { ProjectDto } from '@shiplean/core/api/projects';
import type { UserRef } from '@shiplean/core/api/refs';
import type { FeatureBoardViewDto } from '@shiplean/core/api/views';
import { useFeatureBoard } from '../features/featureBoard/featureBoardApi';
import { featureBoardLayout, featureOfStory } from '../features/featureBoard/featureBoardLayout';
import { FeatureBoardHeader } from '../features/featureBoard/FeatureBoardHeader';
import { FeatureBoardSections } from '../features/featureBoard/FeatureBoardSections';
import { featureBoardTestIds as boardIds } from '../features/featureBoard/testIds';
import { pagesTestIds } from '../features/pages/testIds';
import { CardFeatureContext } from '../features/taskboard/cards/CardFeatureContext';
import type { SheetAction } from '../touch/ActionSheet';
import { routePath } from '../routes';
import { collapseAllMap } from '../features/taskboard/grid/boardRowIds';
import { useOpenCardSettings } from '../features/taskboard/grid/useOpenCardSettings';
import { faceCounts } from '../features/taskboard/grid/faceFilter';
import { AddStoryBox } from '../features/taskboard/grid/AddStoryBox';
import { StickyBarFrame } from '../features/taskboard/grid/StickyBarFrame';
import { TaskboardToolbar } from '../features/taskboard/grid/TaskboardToolbar';
import { TaskboardDnd } from '../features/taskboard/moves/TaskboardDnd';
import type { TaskboardScope } from '../features/taskboard/taskboardScope';
import { useSetParentState, useTaskboardGrouping } from '../features/taskboard/taskboardApi';
import { QueryFailure } from '../pages/QueryFailure';
import { fetchMe, meKey } from '../queries/shared';

export interface FeatureBoardSlotProps {
  project: ProjectDto;
  itemKey: string;
}

/** One Feature's board: the Taskboard's toolbar and grid, scoped to the Feature, under its header and roll-up. */
export function FeatureBoardSlot({ project, itemKey }: FeatureBoardSlotProps) {
  const { query: board, scope } = useFeatureBoard(project.id, itemKey);
  // As on the other pages: the failure states only while there is no data to show.
  if (board.data === undefined || scope === undefined) {
    return board.isError ? (
      <QueryFailure error={board.error} />
    ) : (
      <p data-testid={boardIds.loading} className="p-4 text-ink-muted">
        Loading the Feature board…
      </p>
    );
  }
  return <LoadedBoard project={project} scope={scope} view={board.data} />;
}

function LoadedBoard({
  project,
  scope,
  view,
}: {
  project: ProjectDto;
  scope: TaskboardScope;
  view: FeatureBoardViewDto;
}) {
  const { loaded, grouping, setGrouping } = useTaskboardGrouping();
  const setState = useSetParentState(project.id, scope);
  const navigate = useNavigate();
  const openCardSettings = useOpenCardSettings();
  const meDto = useQuery({ queryKey: meKey, queryFn: fetchMe }).data;
  const me: UserRef | undefined = meDto && {
    id: meDto.id,
    name: meDto.name,
    initials: meDto.initials,
    avatarColour: meDto.avatarColour,
    photoUrl: meDto.photoUrl,
  };
  const [faces, setFaces] = useState<ReadonlySet<string>>(new Set());
  // Section collapse is page state, by Feature id.
  const [closedSections, setClosedSections] = useState<ReadonlySet<string>>(new Set());
  const [adding, setAdding] = useState(false);
  // Rows the user has opened or closed, by row id; every other row follows its default (a completed story starts collapsed).
  const [toggled, setToggled] = useState<ReadonlyMap<string, boolean>>(new Map());

  const people: UserRef[] = view.peopleRows.flatMap((r) => (r.person ? [r.person] : []));
  const toggleFace = (id: string) =>
    setFaces((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  // Stable, so the cards' drag refs are not re-attached on every render.
  const onLanded = useCallback(
    (rowId: string) => setToggled((current) => new Map(current).set(rowId, false)),
    [],
  );
  const layout = useMemo(() => featureBoardLayout(view), [view]);
  const features = useMemo(() => featureOfStory(view), [view]);
  const toggleSection = (sectionId: string) =>
    setClosedSections((current) => {
      const next = new Set(current);
      if (!next.delete(sectionId)) next.add(sectionId);
      return next;
    });
  const more: SheetAction[] = [
    {
      id: 'collapse-all',
      label: 'Collapse all stories',
      onSelect: () => setToggled(collapseAllMap(view, true)),
    },
    {
      id: 'expand-all',
      label: 'Expand all stories',
      onSelect: () => setToggled(collapseAllMap(view, false)),
    },
    {
      id: 'card-settings',
      label: 'Card settings',
      hint: 'Shared with the Taskboard',
      trailing: 'chevron',
      group: '',
      onSelect: openCardSettings,
    },
    {
      id: 'open-feature',
      label: `Open ${view.header.key}`,
      hint: view.header.title,
      detail: '↗',
      group: '',
      onSelect: () =>
        void navigate(routePath('workItem', { key: project.key, itemKey: view.header.key })),
    },
  ];
  const isCollapsed = (rowId: string, completed: boolean) => toggled.get(rowId) ?? completed;

  return (
    <div data-testid={pagesTestIds.slotFeatureBoard}>
      <FeatureBoardHeader projectKey={project.key} header={view.header} sections={layout} />
      <StickyBarFrame
        bar={
          <>
            <TaskboardToolbar
              grouping={grouping}
              onGroupingChange={setGrouping}
              people={people}
              faces={faces}
              faceCounts={faceCounts(view, grouping)}
              onFaceToggle={toggleFace}
              onFacesClear={() => setFaces(new Set())}
              more={more}
              moreLabel="Feature board"
              onAddStory={() => setAdding(true)}
            />
            {adding ? (
              <AddStoryBox
                projectId={project.id}
                scope={scope}
                destination={view.header.key}
                onClose={() => setAdding(false)}
              />
            ) : null}
          </>
        }
      >
        {!loaded ? (
          <p data-testid={boardIds.loading} className="p-4 text-ink-muted">
            Loading the Feature board…
          </p>
        ) : (
          <CardFeatureContext.Provider value={features.size > 0 ? features : null}>
            <TaskboardDnd
              projectId={project.id}
              scope={scope}
              view={view}
              grouping={grouping}
              me={me}
              onLanded={onLanded}
            >
              <FeatureBoardSections
                projectKey={project.key}
                projectId={project.id}
                scope={scope}
                view={view}
                grouping={grouping}
                faces={faces}
                me={me}
                closedSections={closedSections}
                onToggleSection={toggleSection}
                isCollapsed={isCollapsed}
                onToggle={(rowId, completed) =>
                  setToggled((current) =>
                    new Map(current).set(rowId, !isCollapsed(rowId, completed)),
                  )
                }
                onSetState={(id, key, revision, stateId) =>
                  setState.mutate({ id, key, revision, stateId })
                }
              />
            </TaskboardDnd>
          </CardFeatureContext.Provider>
        )}
      </StickyBarFrame>
    </div>
  );
}
