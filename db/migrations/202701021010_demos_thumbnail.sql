-- The image an agent sends with a demo's video, kept as an attachment of the demo's hidden item, and what YouTube did not take (its thumbnail) for a
-- video that is up.
ALTER TABLE sprint
    ADD COLUMN demo_thumbnail_attachment_id uuid REFERENCES attachment (id),
    ADD COLUMN demo_youtube_warning         text;

ALTER TABLE feature_demo
    ADD COLUMN thumbnail_attachment_id uuid REFERENCES attachment (id),
    ADD COLUMN youtube_warning         text;
