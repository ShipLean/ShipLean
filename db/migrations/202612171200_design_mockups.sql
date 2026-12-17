-- SHIP-2473 Design › Mock-ups: a picture or HTML page on a Feature can be marked as a screen mock-up, and a project can turn the Design section on.
ALTER TABLE attachment ADD COLUMN screen_mockup boolean NOT NULL DEFAULT false;
CREATE INDEX ix_attachment_screen_mockup ON attachment (work_item_id) WHERE screen_mockup AND archived_at IS NULL;
ALTER TABLE project ADD COLUMN design_enabled boolean NOT NULL DEFAULT false;
-- attach_file's upload URL carries the mark to the upload (null keeps the mark of the file it replaces).
ALTER TABLE transfer_token ADD COLUMN screen_mockup boolean;
ALTER TABLE transfer_token DROP CONSTRAINT transfer_token_kind_check;
ALTER TABLE transfer_token ADD CONSTRAINT transfer_token_kind_check CHECK (kind IN ('upload', 'download', 'demo', 'demoLogo', 'agentLog', 'video', 'videoThumbnail', 'mockupFrame'));
