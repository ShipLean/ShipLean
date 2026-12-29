-- One live video attachment by Joel on SHIP-101 (Checkout v2, a Feature): eight silent seconds of SHIP-104's dashboard, H.264 at 1280x720.
-- The bytes are in Blobs/Files, read by SeedAttachmentBlobs, and size_bytes matches them.
INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at)
VALUES
    ('00000005-0000-4000-8003-000000000921', '00000005-0000-4000-8001-000000000101', 'dashboard-tour.mp4', 'video/mp4', 64785,
     'seed/demo/dashboard-tour.mp4', '0199f000-0000-7000-8000-000000000001', now() - interval '2 days');
