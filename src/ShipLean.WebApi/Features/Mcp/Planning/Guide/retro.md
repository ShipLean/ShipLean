# Retro: <plan or wave name>, <date>

TL;DR: <What actually slowed it down, in plain words.>

## Budget

With <items>, this would need about <n>k tokens across <n> agents instead of <n>k across <n>.

## Token estimates

The table and the Overall numbers come from `plan_status` (`estimates` has the totals). Recount them if you filled in a number yourself.

| Task | Estimate | Actual | Actual ÷ estimate | Starting context | Compactions | Measured? |
|---|---|---|---|---|---|---|
| | | | | | | |

Actual is the largest the agent's context got. If a task has no measured number, read it from the agent's transcript now if you can. If you can't, write "guess" or "unknown".

- **Overall:** <Median actual ÷ estimate, tasks over estimate, tasks over 100k, compactions, and how many tasks have a measured number. Then the orchestrator's own context.>
- **Why the estimates were off:** <For each task over 1.5 times its estimate or compacted, the cause and the evidence: starting context left out, more reads than listed, repeated test output, fix rounds, rebases, or a task that should have been split.>
- **Starting context:** <The median, and its share of 100k. Over about 30k, list what fills it: instruction files, skills, tool servers, memory, the launch prompt. Name what this work did not need.>
- **Change for next time:** <The number or rule the next plan should use. Repeat it under "What to change next time", which the next plan reads.>

## Timeline

| Task | Wave | Model role | Started | Finished | Test runs | Review rounds | Notes |
|---|---|---|---|---|---|---|---|
| Setup (orchestrator) | | | | | | | |
| Agent 0 | 0 | | | | | | |

## Constraint breaks

- <Each time an agent waited on another, a wave had an edge, an agent passed about 100k tokens, or a handoff happened outside a contract: what, when, how long it cost, and the plan change that removes it.> (or "none")

## What caused the delays

1. <Cause, and how long it cost.> <What happened, the evidence, the root cause, and whether it was visible beforehand.>

## What went well

- <Keep doing this.>

## Models

- <Which model role did which kind of task, review rounds needed, anything to reassign next time.>

## What to change next time

1. <A rule a future plan can apply, phrased as an instruction.>
