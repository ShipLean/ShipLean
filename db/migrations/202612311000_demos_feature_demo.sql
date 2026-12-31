-- Feature demos: one row per Feature that ever asked for one, with the facts the sprint.demo_* columns hold (the same types and checks, without the
-- prefix), and the videos a remake replaced, shaped like sprint_demo_replaced_video. work_item_id is the demo's own hidden BAU item.
CREATE TABLE feature_demo (
    feature_id             uuid PRIMARY KEY REFERENCES work_item (id),
    work_item_id           uuid UNIQUE REFERENCES work_item (id),
    project_id             uuid NOT NULL REFERENCES project (id),
    video_attachment_id    uuid REFERENCES attachment (id),
    script_attachment_id   uuid REFERENCES attachment (id),
    chapters_attachment_id uuid REFERENCES attachment (id),
    duration_seconds       numeric(9,2),
    requested_by           uuid REFERENCES app_user (id),
    requested_via          text CHECK (requested_via IN ('button', 'mcp')),
    requested_at           timestamptz,
    upload_expires_at      timestamptz,
    delivered_at           timestamptz,
    blocked_message        text,
    waits_for_analysis     boolean NOT NULL DEFAULT false,
    youtube_state          text NOT NULL DEFAULT 'none' CHECK (youtube_state IN ('none', 'pending', 'published', 'failed', 'deleted')),
    youtube_video_id       text,
    youtube_privacy        text CHECK (youtube_privacy IN ('public', 'unlisted', 'private')),
    youtube_failure        text,
    youtube_attempted_at   timestamptz,
    youtube_deleted_at     timestamptz,
    youtube_deleted_by     uuid REFERENCES app_user (id),
    youtube_deleted_agent  text
);
CREATE INDEX ix_feature_demo_youtube_pending ON feature_demo (youtube_attempted_at) WHERE youtube_state = 'pending';

CREATE TABLE feature_demo_replaced_video (
    id                    uuid PRIMARY KEY,
    feature_id            uuid NOT NULL REFERENCES work_item (id),
    work_item_id          uuid NOT NULL REFERENCES work_item (id),   -- the demo's own item
    youtube_video_id      text NOT NULL,
    youtube_privacy       text CHECK (youtube_privacy IN ('public', 'unlisted', 'private')),
    youtube_state         text NOT NULL CHECK (youtube_state IN ('published', 'deleted')),
    published_at          timestamptz NOT NULL,                      -- the demo's youtube_attempted_at
    replaced_at           timestamptz NOT NULL DEFAULT now(),
    youtube_deleted_at    timestamptz,
    youtube_deleted_by    uuid REFERENCES app_user (id),
    youtube_deleted_agent text
);
CREATE UNIQUE INDEX ux_feature_demo_replaced_video ON feature_demo_replaced_video (youtube_video_id);
CREATE INDEX ix_feature_demo_replaced_video_item ON feature_demo_replaced_video (work_item_id);
