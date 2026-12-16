-- Videos published from a work item to its project's YouTube channel (SHIP-2484). publish_video writes the row and a 'video' upload link; the upload
-- attaches the MP4 to the item and points attachment_id at it; ItemVideoYouTubePublisher forwards it. A sprint demo's video is not here: its state is on the sprint.
CREATE TABLE item_video (
    id                   uuid PRIMARY KEY,
    work_item_id         uuid NOT NULL REFERENCES work_item (id),
    title                text NOT NULL,
    description          text NOT NULL,
    visibility           text CHECK (visibility IN ('public', 'unlisted', 'private')),  -- null: the channel's
    attachment_id        uuid REFERENCES attachment (id),                                 -- null until the upload lands
    requested_by         uuid NOT NULL REFERENCES app_user (id),
    created_at           timestamptz NOT NULL DEFAULT now(),
    delivered_at         timestamptz,
    youtube_state        text NOT NULL DEFAULT 'none' CHECK (youtube_state IN ('none', 'pending', 'published', 'failed')),
    youtube_video_id     text,
    youtube_privacy      text CHECK (youtube_privacy IN ('public', 'unlisted', 'private')),
    youtube_failure      text,
    youtube_attempted_at timestamptz
);
CREATE UNIQUE INDEX ux_item_video_attachment ON item_video (attachment_id) WHERE attachment_id IS NOT NULL;
CREATE INDEX ix_item_video_work_item ON item_video (work_item_id);
CREATE INDEX ix_item_video_youtube_pending ON item_video (youtube_attempted_at) WHERE youtube_state = 'pending';

ALTER TABLE transfer_token DROP CONSTRAINT transfer_token_kind_check;
ALTER TABLE transfer_token ADD CONSTRAINT transfer_token_kind_check CHECK (kind IN ('upload', 'download', 'demo', 'demoLogo', 'agentLog', 'video'));
ALTER TABLE transfer_token ADD COLUMN video_id uuid REFERENCES item_video (id);
