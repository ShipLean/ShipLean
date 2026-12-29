-- Design on SHIP, and four live attachments by Joel on the Feature SHIP-104 (New, so labelled Proposed): dashboard.html, dashboard-light.png and
-- dashboard-dark.png (marked as screen mock-ups) and dashboard.css (not marked; the page links it by name). The bytes are in Blobs/Files, read by
-- SeedAttachmentBlobs, and every size_bytes matches them. SHIP is the only project with Design turned on.
UPDATE project SET design_enabled = true WHERE key = 'SHIP';

INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, screen_mockup)
VALUES
    ('00000005-0000-4000-8003-000000000911', '00000005-0000-4000-8001-000000000104', 'dashboard.html', 'text/html', 2796,
     'seed/design/dashboard.html', '0199f000-0000-7000-8000-000000000001', now() - interval '4 days', true),
    ('00000005-0000-4000-8003-000000000912', '00000005-0000-4000-8001-000000000104', 'dashboard-light.png', 'image/png', 77089,
     'seed/design/dashboard-light.png', '0199f000-0000-7000-8000-000000000001', now() - interval '3 days', true),
    ('00000005-0000-4000-8003-000000000913', '00000005-0000-4000-8001-000000000104', 'dashboard-dark.png', 'image/png', 77926,
     'seed/design/dashboard-dark.png', '0199f000-0000-7000-8000-000000000001', now() - interval '3 days', true),
    ('00000005-0000-4000-8003-000000000914', '00000005-0000-4000-8001-000000000104', 'dashboard.css', 'text/css', 2062,
     'seed/design/dashboard.css', '0199f000-0000-7000-8000-000000000001', now() - interval '4 days', false);
