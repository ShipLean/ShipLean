# Estimates

A project estimates in one of two units: story points, which is the default, or tokens, how much context an agent is expected to use for the work. A project admin picks it under **Estimates** in the project's Sprints & forecast settings, or an agent does with `update_project_settings` ([MCP](mcp.md#estimates)).

A points project has velocity, capacity and burndown. The rest of this page is about token projects.

## Sums and what is left

- A Task, Story, Bug, action item, Feature or Epic shows its own estimate. Without one it shows the sum of what is under it, marked `Σ`.
- An own number wins over the sum. The sum of whatever contains the item takes that number and nothing below it.
- Closed items count in an item's sum. A removed item doesn't count, but the items under it still count for the item above.
- A closed item with its own estimate has nothing left. An item without one has left whatever the items under it have left.
- BAU and Meeting items have no estimate. They add nothing to a sum and never count as unestimated.
- An item with no estimate and none under it shows `?`, which is not 0. A sum that is missing some says how many, such as `+2?`. A total where nothing is estimated shows `?` as well.
- In a total of a group of items, such as a sprint or a board, a nested item is counted once. On a board where an item and one under it are in different lanes, each lane counts its own. A sprint's total adds up its stories, bugs and action items. A task with no story isn't in it.
- An own estimate turns amber on a Task when it is over 100k. The sum beside an own estimate turns amber when it is more than 25% over it.

A filter never changes an item's sum. It can change a total: a board lane and the Backlog section in planning add up only the items shown. A sprint's total ignores the filter. Boards show what is left, so closed cards aren't in their totals.

## How numbers are written

`850`, `12.4k`, `1.25m`, `3b`, `2t`: at most three significant digits, lower case, no trailing zeros. Longer numbers are rounded, so 123,456 shows as `123k`; hover over it for the full number.

You can type the same forms, in either case. Commas may group thousands, so `12,400` is accepted and `1,5k` is refused. A plain number is that many tokens, so `60` is 60. An empty field means not estimated. Negative numbers, words, parts of a token and anything over 999t are refused.

## What is hidden

A token project hides story points, capacity, velocity, burndown, forecast and points by state. A sprint shows one total and what is left of it.

Filters, lanes and style rules that use points are not converted. They still test the hidden points, so change them to Estimate.

In a token project, writing points to an item is refused. In a points project, writing a token estimate is refused. Clearing either one is always allowed. A change to several items at once and the Jira import aren't checked: a value in the other unit is stored, hidden.

## Switching

Switching to tokens turns each `ctx:<n>k` tag into an estimate of `n` thousand tokens and removes the tag. An item that already has an estimate keeps it and only loses the tag. Points are not converted to tokens.

The switch is refused, and nothing is saved, while an automation's agent works on an item with a `ctx:` tag, or if tagged items change while you save. Try again afterwards.

Switching back to points shows the points again. The token estimates are kept and hidden, and show again if you switch to tokens once more. The `ctx:` tags don't come back.

## Estimates against actuals

`capture_plan` takes each task's size as `estimate` or `context_k`. A token project stores it as the task's estimate, a points project as a `ctx:` tag. When an agent stops it sends `report_task` the largest its context got, in thousands of tokens, and whether it measured that or guessed. This works in both units.

- `plan_status` shows each task's size beside what it used, with a summary of the plan.
- Only measured numbers count in the medians.
- `capture_plan` warns when a task is sized below the median that finished tasks of its model role used. A role needs 10 measured tasks, and the last 30 count.
- The run retro has a Token estimates section.
