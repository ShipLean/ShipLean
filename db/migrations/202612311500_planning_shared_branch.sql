-- A Feature's shared branch (the git branch its plan's agents push to) gets a column of its own. capture_plan used to keep it as a
-- branch:<name> tag, which filled the boards with long tags and was lost when someone removed one.
ALTER TABLE work_item ADD COLUMN shared_branch text
    CONSTRAINT ck_work_item_shared_branch CHECK (shared_branch IS NULL OR (type = 'feature' AND char_length(shared_branch) BETWEEN 1 AND 200));

-- Moves the tags over: the first branch: tag that is a plain git branch name (GitBranchName) becomes the column, and every such tag goes.
-- A tag that is not a plain name was typed by a person and stays. The other tags keep their order. The revision and the changed
-- date stay as they are, since nobody edited the item.
WITH tagged AS (
    SELECT w.id, t.tag, t.position, substr(t.tag, length('branch:') + 1) AS branch
    FROM work_item w
    CROSS JOIN LATERAL unnest(w.tags) WITH ORDINALITY AS t (tag, position)
    WHERE w.type = 'feature' AND t.tag LIKE 'branch:%'
), plain AS (
    SELECT id, tag, position, branch
    FROM tagged
    WHERE branch ~ '^[A-Za-z0-9._/-]{1,200}$' AND branch !~ '^[-./]|\.\.|//|/\.|[/.]$|\.lock$'
), moved AS (
    SELECT id, (array_agg(branch ORDER BY position))[1] AS branch, array_agg(tag) AS gone
    FROM plain
    GROUP BY id
)
UPDATE work_item w
SET shared_branch = moved.branch,
    tags = ARRAY(SELECT kept.tag FROM unnest(w.tags) WITH ORDINALITY AS kept (tag, position) WHERE kept.tag <> ALL (moved.gone) ORDER BY kept.position)
FROM moved
WHERE w.id = moved.id;
