import { useState } from 'react';
import type { DemoAssetDto, DemoAssetsDto } from '@shiplean/core/api/demos';
import type { ProjectDto } from '@shiplean/core/api/projects';
import { demosTestIds as ids } from '../../../demos/testIds';
import { Panel } from '../../draft/Panel';
import { AssetDialog } from './AssetDialog';
import { AssetPreview } from './AssetPreview';
import { AssetRowLayout } from './AssetRowLayout';
import { AudioAssetRow } from './AudioAssetRow';
import { ClipAssetRow } from './ClipAssetRow';
import { KIND_LINES, KIND_TITLES, groupByKind } from './assetKinds';

export interface AssetsPanelProps {
  project: ProjectDto;
  assets: DemoAssetsDto;
  readOnly: boolean;
}

const INTRO =
  "Files this project's videos reuse. Agents choose one by its name, its kind and when to use it.";
const MEMBER_LINE = 'A project admin can add and change them.';
const EMPTY =
  'Add the music, voices, logos, images, fonts and clips your videos reuse, and say when to use each one. Agents look here before they make a video.';

/** A project's music, voices, logos, images, fonts and clips for its videos. */
export function AssetsPanel({ project, assets, readOnly }: AssetsPanelProps) {
  // The asset the dialog is open for: null inside the object is Add, no object is closed.
  const [editing, setEditing] = useState<{ asset: DemoAssetDto | null } | null>(null);
  const [playingId, setPlayingId] = useState<string | null>(null);
  const playback = { playingId, setPlayingId };
  const list = assets.assets;

  return (
    <Panel
      title="Assets"
      testId={ids.demoAssetsPanel}
      count={list.length === 0 ? undefined : list.length}
      action={
        readOnly ? undefined : (
          <button
            type="button"
            data-testid={ids.demoAssetsAdd}
            className="btn-signal touch:min-h-[var(--touch-target)]"
            onClick={() => setEditing({ asset: null })}
          >
            Add asset
          </button>
        )
      }
    >
      {list.length === 0 ? (
        <div
          data-testid={ids.demoAssetsEmpty}
          className="grid gap-3 py-1.5 text-[length:var(--text-sm)]"
        >
          <strong className="font-semibold text-ink">No assets yet</strong>
          <p className="text-ink-muted">{EMPTY}</p>
          {readOnly ? <p className="text-ink-muted">{MEMBER_LINE}</p> : null}
        </div>
      ) : (
        <div className="-m-4">
          <p className="px-4 pt-3.5 pb-2.5 text-[length:var(--text-sm)] text-ink-muted">
            {INTRO}
            {readOnly ? ` ${MEMBER_LINE}` : null}
          </p>
          {groupByKind(list).map((group) => (
            <section
              key={group.kind}
              data-testid={ids.demoAssetGroup}
              aria-label={KIND_TITLES[group.kind]}
              className="border-t border-edge"
            >
              <div className="flex flex-wrap items-baseline gap-2 px-4 pt-3 pb-1.5 text-[length:var(--text-xs)] text-ink-muted touch:px-3">
                <h3 className="text-[length:var(--text-sm)] font-semibold text-ink">
                  {KIND_TITLES[group.kind]}
                </h3>
                <span>{group.assets.length}</span>
                {KIND_LINES[group.kind] === undefined ? null : (
                  <span>{KIND_LINES[group.kind]}</span>
                )}
              </div>
              <ul>
                {group.assets.map((asset) => {
                  const onEdit = readOnly ? undefined : () => setEditing({ asset });
                  if (asset.preview === 'audio') {
                    return (
                      <AudioAssetRow
                        key={`${asset.id}:${asset.contentUrl}`}
                        asset={asset}
                        playback={playback}
                        onEdit={onEdit}
                      />
                    );
                  }
                  if (asset.preview === 'video') {
                    return (
                      <ClipAssetRow
                        key={`${asset.id}:${asset.contentUrl}`}
                        asset={asset}
                        playback={playback}
                        onEdit={onEdit}
                      />
                    );
                  }
                  return (
                    <AssetRowLayout
                      key={asset.id}
                      asset={asset}
                      preview={<AssetPreview asset={asset} />}
                      onEdit={onEdit}
                    />
                  );
                })}
              </ul>
            </section>
          ))}
        </div>
      )}
      {editing === null ? null : (
        <AssetDialog
          projectId={project.id}
          assets={assets}
          asset={editing.asset}
          onClose={() => setEditing(null)}
        />
      )}
    </Panel>
  );
}
