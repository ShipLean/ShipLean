-- SHIP-2607: an @mention in a design comment or reply reaches the mentioned person's Inbox (D33). A separate table from
-- comment_mention, which has a foreign key to comment(id). Rows are never deleted: seen and withdrawn are states.
CREATE TABLE design_comment_mention (
    id                uuid PRIMARY KEY,
    design_comment_id uuid NOT NULL REFERENCES design_comment (id),
    work_item_id      uuid NOT NULL REFERENCES work_item (id),
    user_id           uuid NOT NULL REFERENCES app_user (id),
    state             text NOT NULL DEFAULT 'open' CHECK (state IN ('open', 'seen', 'withdrawn')),
    created_at        timestamptz NOT NULL,
    closed_at         timestamptz,
    CONSTRAINT ux_design_comment_mention_comment_user UNIQUE (design_comment_id, user_id)
);
CREATE INDEX ix_design_comment_mention_open ON design_comment_mention (user_id) WHERE state = 'open';
