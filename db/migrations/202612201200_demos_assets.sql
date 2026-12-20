-- Demo assets: a project's music, voices, logos, images, fonts and clips for its videos. A file belongs to a work item or to a project, and a link to a project's file has no work item.

-- A file belongs to a work item, or to a project (a demo asset's file).
ALTER TABLE attachment ALTER COLUMN work_item_id DROP NOT NULL;
ALTER TABLE attachment ADD COLUMN project_id uuid REFERENCES project (id);
ALTER TABLE attachment ADD CONSTRAINT ck_attachment_owner CHECK ((work_item_id IS NULL) <> (project_id IS NULL));
ALTER TABLE attachment ADD CONSTRAINT ck_attachment_project_file CHECK (project_id IS NULL OR (search_text IS NULL AND NOT screen_mockup AND NOT design));

CREATE TABLE demo_asset (
    id            uuid PRIMARY KEY,
    project_id    uuid NOT NULL REFERENCES project (id),
    attachment_id uuid NOT NULL UNIQUE REFERENCES attachment (id),   -- the current file
    name          text NOT NULL CHECK (char_length(name) BETWEEN 1 AND 120),
    kind          text NOT NULL CHECK (kind IN ('music', 'voice', 'logo', 'image', 'font', 'clip', 'other')),
    when_to_use   text CHECK (char_length(when_to_use) BETWEEN 1 AND 500),
    source        text CHECK (char_length(source) BETWEEN 1 AND 300),
    created_by    uuid NOT NULL REFERENCES app_user (id),
    created_at    timestamptz NOT NULL,
    updated_by    uuid NOT NULL REFERENCES app_user (id),
    updated_at    timestamptz NOT NULL,
    archived_at   timestamptz
);
CREATE UNIQUE INDEX ux_demo_asset_live_name ON demo_asset (project_id, lower(name)) WHERE archived_at IS NULL;

-- A link to a project's file has no work item.
ALTER TABLE transfer_token ALTER COLUMN work_item_id DROP NOT NULL;
ALTER TABLE transfer_token ADD COLUMN project_id uuid REFERENCES project (id);
ALTER TABLE transfer_token ADD COLUMN asset_draft jsonb;             -- what an upload link will save
ALTER TABLE transfer_token DROP CONSTRAINT transfer_token_kind_check;
ALTER TABLE transfer_token ADD CONSTRAINT transfer_token_kind_check CHECK (kind IN ('upload', 'download', 'demo', 'demoLogo', 'agentLog', 'video', 'videoThumbnail', 'mockupFrame', 'designFrame', 'designUpload', 'demoAsset', 'demoAssetUpload'));
ALTER TABLE transfer_token ADD CONSTRAINT ck_transfer_token_owner CHECK (
    (kind IN ('demoAsset', 'demoAssetUpload')) = (project_id IS NOT NULL) AND (project_id IS NULL) = (work_item_id IS NOT NULL));
ALTER TABLE transfer_token ADD CONSTRAINT ck_transfer_token_asset CHECK (
    (kind = 'demoAssetUpload') = (asset_draft IS NOT NULL) AND (kind <> 'demoAsset' OR attachment_id IS NOT NULL));
