import { useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useSprintsEnabled } from '../../shell/useSprintsEnabled';
import { useBacklogAdd } from '../bulk/useBacklogAdd';
import { useSelection } from '../selection/useSelection';
import { newestBacklogView } from './newestBacklogView';
import { AddStoreContext, createAddStore } from './useAddChain';

function Store({
  projectId,
  projectKey,
  children,
}: {
  projectId: string;
  projectKey: string;
  children: ReactNode;
}) {
  const [store] = useState(createAddStore);
  const add = useBacklogAdd(projectId, projectKey);
  const queryClient = useQueryClient();
  const selection = useSelection();
  const sprintsOn = useSprintsEnabled();
  // The store reads the newest of these when a queued write starts, so they are bound on every render.
  store.bind({
    sprintsOn,
    add: add.mutateAsync,
    focus: selection.setFocused,
    // The backlog view read last, to place a row by the order and sprints it shows; opening the row asks for nothing.
    view: () => newestBacklogView(queryClient, projectId, sprintsOn),
  });
  return <AddStoreContext.Provider value={store}>{children}</AddStoreContext.Provider>;
}

/** The add rows' state for one backlog screen. A new project starts a new store, so nothing carries over. */
export function AddBelowProvider(props: {
  projectId: string;
  projectKey: string;
  children: ReactNode;
}) {
  return <Store key={props.projectId} {...props} />;
}
