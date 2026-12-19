-- Design review on SHIP, and one design on the Feature SHIP-104: review.html (marked as a design, not as a screen mock-up), whose forms D4, D5 and Q2 match
-- the open decisions D4 and D5 and the open question Q2 below (SHIP-104 had none). One comment from Joel is pinned on its #opt-card. The bytes are in
-- SeedAttachmentBlobs and the size_bytes matches them.
UPDATE project SET design_review_enabled = true WHERE key = 'SHIP';

INSERT INTO attachment (id, work_item_id, name, content_type, size_bytes, storage_ref, uploaded_by, created_at, design)
VALUES
    ('00000005-0000-4000-8003-000000000915', '00000005-0000-4000-8001-000000000104', 'review.html', 'text/html', 9027,
     'seed/design/review.html', '0199f000-0000-7000-8000-000000000001', now() - interval '2 days', true);

INSERT INTO decision (id, work_item_id, number, question, recommended, alternatives, current_answer, created_by_user_id, created_agent_name, created_at, updated_at)
VALUES
    ('0000000b-0000-4000-8004-000000000004', '00000005-0000-4000-8001-000000000104', 4, 'What happens to the steps someone skips?',
     'A card on Recordings', '["Only in Settings"]'::jsonb, 'A card on Recordings', '0199f000-0000-7000-8000-000000000001', 'Claude Code',
     now() - interval '2 days', now() - interval '2 days'),
    ('0000000b-0000-4000-8004-000000000005', '00000005-0000-4000-8001-000000000104', 5, 'What does the first step show?',
     'A welcome with the list of steps', '["Straight to languages"]'::jsonb, 'A welcome with the list of steps', '0199f000-0000-7000-8000-000000000001', 'Claude Code',
     now() - interval '2 days', now() - interval '2 days');

INSERT INTO question (id, work_item_id, number, text, created_by_user_id, created_agent_name, created_at)
VALUES
    ('0000000b-0000-4000-8005-000000000002', '00000005-0000-4000-8001-000000000104', 2, 'What should an admin see at the end that other people don’t?',
     '0199f000-0000-7000-8000-000000000001', 'Claude Code', now() - interval '2 days');

INSERT INTO ask_event (id, work_item_id, decision_id, question_id, kind, to_answer, to_kind, by_user_id, agent_name, at)
VALUES
    ('0000000b-0000-4000-8006-000000000004', '00000005-0000-4000-8001-000000000104', '0000000b-0000-4000-8004-000000000004', NULL, 'raised',
     'A card on Recordings', 'recommended', '0199f000-0000-7000-8000-000000000001', 'Claude Code', now() - interval '2 days'),
    ('0000000b-0000-4000-8006-000000000005', '00000005-0000-4000-8001-000000000104', '0000000b-0000-4000-8004-000000000005', NULL, 'raised',
     'A welcome with the list of steps', 'recommended', '0199f000-0000-7000-8000-000000000001', 'Claude Code', now() - interval '2 days'),
    ('0000000b-0000-4000-8006-000000000012', '00000005-0000-4000-8001-000000000104', NULL, '0000000b-0000-4000-8005-000000000002', 'asked',
     NULL, NULL, '0199f000-0000-7000-8000-000000000001', 'Claude Code', now() - interval '2 days');

INSERT INTO design_comment (id, work_item_id, design_name, attachment_id, parent_id, author_id, by_agent, body, selector, anchor_name, text_start, text_end,
                            quote, snippet, created_at)
VALUES
    ('00000005-0000-4000-8004-000000000916', '00000005-0000-4000-8001-000000000104', 'review.html', '00000005-0000-4000-8003-000000000915', NULL,
     '0199f000-0000-7000-8000-000000000001', false, 'Could the card say how long the skipped steps take in total, not each?', '#opt-card', 'Option A card',
     NULL, NULL, 'A card on Recordings', '<div class="opt" id="opt-card" data-name="Option A card"><img id="shot-card" data-name="Finish setting up card" alt="Recordings with a Finish setting up card">',
     now() - interval '1 day');
