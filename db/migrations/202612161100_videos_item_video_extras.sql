-- What publish_video can send YouTube besides the title, description and privacy (SHIP-2485): tags, a category, the language of the text and the audio,
-- a playlist to add the video to, and a custom thumbnail. A thumbnail comes on a second one-use link (kind 'videoThumbnail'); thumbnail_expires_at is that
-- link's expiry, and the video waits for the thumbnail until it lands or the link expires. youtube_warning says what didn't stick on a published video
-- (the thumbnail or the playlist), which never fails the video itself.
ALTER TABLE item_video ADD COLUMN tags                    text[] NOT NULL DEFAULT '{}';
ALTER TABLE item_video ADD COLUMN category_id             text;
ALTER TABLE item_video ADD COLUMN language                text;
ALTER TABLE item_video ADD COLUMN playlist_id             text;
ALTER TABLE item_video ADD COLUMN thumbnail_expires_at    timestamptz;
ALTER TABLE item_video ADD COLUMN thumbnail_attachment_id uuid REFERENCES attachment (id);
ALTER TABLE item_video ADD COLUMN youtube_warning         text;

ALTER TABLE transfer_token DROP CONSTRAINT transfer_token_kind_check;
ALTER TABLE transfer_token ADD CONSTRAINT transfer_token_kind_check CHECK (kind IN ('upload', 'download', 'demo', 'demoLogo', 'agentLog', 'video', 'videoThumbnail'));
