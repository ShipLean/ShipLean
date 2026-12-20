import { useState } from 'react';
import type { DemoAssetsDto } from '@shiplean/core/api/demos';
import { ToastHost } from '../../../../../components/ToastHost';
import { useQueryClient } from '@tanstack/react-query';
import { demoSettingsKey, useDemoSettings } from '../../../../demos/demosApi';
import { AssetDialog } from '../AssetDialog';

import { harnessIds } from './harnessIds';

function Opened({
  projectId,
  assets,
  assetId,
}: {
  projectId: string;
  assets: DemoAssetsDto;
  assetId: string | null;
}) {
  // Like the panel: the asset is picked once, from the list as it was when the dialog opened.
  const [picked] = useState(() => assets.assets.find((asset) => asset.id === assetId) ?? null);
  const [open, setOpen] = useState(true);
  const [closes, setCloses] = useState(0);
  const queryClient = useQueryClient();
  return (
    <>
      <button
        type="button"
        data-testid={harnessIds.refresh}
        onClick={() => void queryClient.invalidateQueries({ queryKey: demoSettingsKey(projectId) })}
      >
        Refresh
      </button>
      <button type="button" data-testid={harnessIds.reopen} onClick={() => setOpen(true)}>
        Reopen
      </button>
      <span data-testid={harnessIds.closes}>{closes}</span>
      <span data-testid={harnessIds.names}>
        {assets.assets.map((asset) => asset.name).join('|')}
      </span>
      {open ? (
        <AssetDialog
          projectId={projectId}
          assets={assets}
          asset={picked}
          onClose={() => {
            setOpen(false);
            setCloses((count) => count + 1);
          }}
        />
      ) : null}
    </>
  );
}

/** The dialog as the Assets panel mounts it: its list comes from the cached settings, and toasts show. */
export function AssetDialogHarness({
  projectId,
  assetId,
}: {
  projectId: string;
  assetId: string | null;
}) {
  const settings = useDemoSettings(projectId);
  return (
    <>
      {settings.data === undefined ? null : (
        <Opened projectId={projectId} assets={settings.data.assets} assetId={assetId} />
      )}
      <ToastHost />
    </>
  );
}
