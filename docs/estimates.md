# Estimates

A project estimates in one of two units: story points, which is the default, or tokens, the size of an agent's context window. A project admin picks it under **Estimates** in the project's Sprints & forecast settings, or an agent does with `update_project_settings` ([MCP](mcp.md#estimates)).

A points project has velocity, capacity and burndown. The rest of this page is about token projects.

## Sums and what is left

- A Task, Story, Bug, action item, Feature or Epic shows its own estimate. Without one it shows the sum of what is under it, marked `Σ`.
- An own number wins over the sum. The sum of whatever contains the item takes that number and nothing below it.
- Closed items count in every sum. A removed item doesn't count, but the items under it still count for the item above.
- A closed item with its own estimate has nothing left. An item without one has left whatever the items under it have left.
- BAU and Meeting items take no estimate. ShipLean never counts one of theirs, or counts them as missing.
- An item with no estimate and none under it shows `?`, which is not 0. A sum that is missing some says how many, such as `+2?`.
- In a total of a group of items, such as a sprint or a board, a nested item is counted once. On a board where an item and one under it are in different lanes, each lane counts its own.
- An own estimate turns amber on a Task when it is over 100k. The sum beside an own estimate turns amber when it is more than 25% over it.

The sums are worked out in one SQL function, `work_item_estimates`. A view's filter never changes them.

## How numbers are written

`850`, `12.4k`, `1.25m`, `3b`, `2t`: at most three significant digits, lower case, no trailing zeros.

You can type the same forms, in either case. `1.5k` is accepted. Commas may group thousands, so `12,400` is accepted and `1,5k` is refused. A plain number is that many tokens, so `60` is 60. An empty field means not estimated. Negative numbers, words, parts of a token and anything over 999t are refused.

## What is hidden

A token project hides story points, capacity, velocity, burndown, forecast and points by state. A sprint shows one total and what is left of it.

In a token project, writing points to an item is refused. In a points project, writing a token estimate is refused. Bulk writes and the Jira import aren't checked, so an import into a token project still stores points, hidden.

## Switching

Switching to tokens turns each `ctx:<n>k` tag into an estimate of `n` thousand tokens and removes the tag. An item that already has an estimate keeps it and only loses the tag. Points are not converted to tokens.

Switching back to points shows the points again. The token estimates are kept and hidden, and show again if you switch to tokens once more. The `ctx:` tags don't come back.

## Estimates against actuals

A plan's task size is the task's estimate: `capture_plan` takes it as `estimate` or `context_k`. When an agent stops it sends `report_task` the largest its context got, in thousands of tokens, and whether it measured that or guessed. This works in both units.

- `plan_status` shows each task's size beside what it used, with a summary of the plan.
- Only measured numbers count in the medians.
- `capture_plan` warns when a task is sized below the median that finished tasks of its model role used. A role needs 10 measured tasks, and the last 30 count.
- The run retro has a Token estimates section.
