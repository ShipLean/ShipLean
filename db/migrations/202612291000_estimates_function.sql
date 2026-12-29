-- Token estimates: what the items under each root add up to (SHIP-177 contract C2). Nothing else computes it.
-- child_sum: the own estimates reached, walking down and stopping below a live item that has one; a removed item is walked
-- through. open_left: those of them whose item is not closed. unestimated: live items reached with no own estimate and no live
-- item anywhere under them. BAU and Meeting items have no estimate. A root with nothing under it has no row.
CREATE FUNCTION work_item_estimates(project uuid, roots uuid[])
RETURNS TABLE (root_id uuid, child_sum bigint, open_left bigint, unestimated int)
LANGUAGE sql STABLE
AS $$
    WITH RECURSIVE walk (id, root_id, live, closed, estimable, own) AS (
        SELECT c.id, c.parent_id, s.category <> 'removed', s.category = 'completed', c.type NOT IN ('bau', 'meeting'),
               CASE WHEN c.type NOT IN ('bau', 'meeting') THEN c.estimate_tokens END
        FROM work_item c JOIN state s ON s.id = c.state_id
        WHERE c.project_id = project AND c.parent_id = ANY(roots)
        UNION ALL
        SELECT c.id, w.root_id, s.category <> 'removed', s.category = 'completed', c.type NOT IN ('bau', 'meeting'),
               CASE WHEN c.type NOT IN ('bau', 'meeting') THEN c.estimate_tokens END
        FROM walk w
        JOIN work_item c ON c.parent_id = w.id AND c.project_id = project
        JOIN state s ON s.id = c.state_id
        -- An item has one parent, so a cycle can only come back through its own root, which ends the walk.
        WHERE c.id <> w.root_id AND NOT (w.live AND w.own IS NOT NULL)
    ),
    reached AS (
        SELECT w.root_id, w.live, w.closed, w.own,
               CASE WHEN w.live AND w.estimable AND w.own IS NULL THEN NOT EXISTS (
                   WITH RECURSIVE under (id, state_id) AS (
                       SELECT c.id, c.state_id FROM work_item c WHERE c.parent_id = w.id AND c.project_id = project
                       UNION
                       SELECT c.id, c.state_id FROM under u JOIN work_item c ON c.parent_id = u.id AND c.project_id = project
                   )
                   SELECT 1 FROM under u JOIN state s ON s.id = u.state_id WHERE s.category <> 'removed'
               ) END AS unestimated
        FROM walk w
    )
    SELECT r.root_id,
           (sum(r.own) FILTER (WHERE r.live))::bigint,
           coalesce(sum(r.own) FILTER (WHERE r.live AND NOT r.closed), 0)::bigint,
           (count(*) FILTER (WHERE r.unestimated))::int
    FROM reached r
    GROUP BY r.root_id
$$;
