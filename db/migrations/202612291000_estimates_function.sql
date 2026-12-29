-- Token estimates: what the items under each root add up to (SHIP-177 contract C2). Nothing else computes it.
-- child_sum: the own estimates reached, walking down and stopping below a live item that has one; a removed item is walked
-- through. open_left: those of them whose item is not closed. unestimated: live items reached with no own estimate and no live
-- item anywhere under them. BAU and Meeting items have no estimate. A root with nothing under it has no row.
-- state is looked up by key per item (LATERAL, OFFSET 0): joined plainly, the planner scans all of it on every call.
-- One walk, and no subquery per item: the planner prices that high enough to JIT-compile the query on every read.
CREATE FUNCTION work_item_estimates(project uuid, roots uuid[])
RETURNS TABLE (root_id uuid, child_sum bigint, open_left bigint, unestimated int)
LANGUAGE sql STABLE
AS $$
    -- leaf: live, could have an estimate and has none; unestimated unless something live turns up under it.
    -- under: the nearest such item above. Each of those is live itself, so marking the nearest one is enough.
    WITH RECURSIVE walk (id, root_id, live, closed, own, leaf, under) AS (
        SELECT c.id, c.parent_id, s.category <> 'removed', s.category = 'completed',
               CASE WHEN c.type NOT IN ('bau', 'meeting') THEN c.estimate_tokens END,
               s.category <> 'removed' AND c.type NOT IN ('bau', 'meeting') AND c.estimate_tokens IS NULL,
               NULL::uuid
        FROM work_item c
        CROSS JOIN LATERAL (SELECT category FROM state x WHERE x.id = c.state_id OFFSET 0) s
        WHERE c.project_id = project AND c.parent_id = ANY(roots)
        UNION ALL
        SELECT c.id, w.root_id, s.category <> 'removed', s.category = 'completed',
               CASE WHEN c.type NOT IN ('bau', 'meeting') THEN c.estimate_tokens END,
               s.category <> 'removed' AND c.type NOT IN ('bau', 'meeting') AND c.estimate_tokens IS NULL,
               CASE WHEN w.leaf THEN w.id ELSE w.under END
        FROM walk w
        -- OFFSET 0 keeps this an index lookup per item: asked one root at a time, the planner otherwise scans every item.
        CROSS JOIN LATERAL (SELECT * FROM work_item i WHERE i.parent_id = w.id AND i.project_id = project OFFSET 0) c
        CROSS JOIN LATERAL (SELECT category FROM state x WHERE x.id = c.state_id OFFSET 0) s
        -- An item has one parent, so a cycle can only come back through its own root. The walk ends on reaching it: the root
        -- adds nothing, but it is under every item on the way round.
        WHERE w.id <> w.root_id AND NOT (w.live AND w.own IS NOT NULL)
    )
    SELECT w.root_id,
           (sum(w.own) FILTER (WHERE w.live AND w.id <> w.root_id))::bigint,
           coalesce(sum(w.own) FILTER (WHERE w.live AND NOT w.closed AND w.id <> w.root_id), 0)::bigint,
           (count(*) FILTER (WHERE w.leaf AND w.id <> w.root_id) - count(DISTINCT w.under) FILTER (WHERE w.live OR w.id = w.root_id))::int
    FROM walk w
    GROUP BY w.root_id
$$;
