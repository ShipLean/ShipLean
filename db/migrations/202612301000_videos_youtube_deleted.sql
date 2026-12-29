-- A video ShipLean put on YouTube can be deleted from there (SHIP-2932), so item videos and sprint demos gain the state 'deleted' with who did it, through
-- which agent and when. A deleted row keeps its YouTube id and privacy. sprint_demo_replaced_video remembers the video a sprint's demo had before it was
-- delivered again, so it can still be found and deleted.
ALTER TABLE item_video DROP CONSTRAINT item_video_youtube_state_check;
ALTER TABLE item_video ADD CONSTRAINT item_video_youtube_state_check CHECK (youtube_state IN ('none', 'pending', 'published', 'failed', 'deleted'));
ALTER TABLE item_video
    ADD COLUMN youtube_deleted_at    timestamptz,
    ADD COLUMN youtube_deleted_by    uuid REFERENCES app_user (id),
    ADD COLUMN youtube_deleted_agent text;

ALTER TABLE sprint DROP CONSTRAINT sprint_demo_youtube_state_check;
ALTER TABLE sprint ADD CONSTRAINT sprint_demo_youtube_state_check CHECK (demo_youtube_state IN ('none', 'pending', 'published', 'failed', 'deleted'));
ALTER TABLE sprint
    ADD COLUMN demo_youtube_deleted_at    timestamptz,
    ADD COLUMN demo_youtube_deleted_by    uuid REFERENCES app_user (id),
    ADD COLUMN demo_youtube_deleted_agent text;

CREATE TABLE sprint_demo_replaced_video (
    id                    uuid PRIMARY KEY,
    sprint_id             uuid NOT NULL REFERENCES sprint (id),
    work_item_id          uuid NOT NULL REFERENCES work_item (id),   -- the demo's own item
    youtube_video_id      text NOT NULL,
    youtube_privacy       text CHECK (youtube_privacy IN ('public', 'unlisted', 'private')),
    youtube_state         text NOT NULL CHECK (youtube_state IN ('published', 'deleted')),
    published_at          timestamptz NOT NULL,                      -- the sprint's demo_youtube_attempted_at
    replaced_at           timestamptz NOT NULL DEFAULT now(),
    youtube_deleted_at    timestamptz,
    youtube_deleted_by    uuid REFERENCES app_user (id),
    youtube_deleted_agent text
);
CREATE UNIQUE INDEX ux_sprint_demo_replaced_video ON sprint_demo_replaced_video (youtube_video_id);
CREATE INDEX ix_sprint_demo_replaced_video_item ON sprint_demo_replaced_video (work_item_id);
